using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.core;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// RebarX's page bodies in a real window's tables (R4 step 1, #310; #987's gate, tests MUST-1), and the press that joins
    /// RebarX's window to the workbook's tables (tests MUST-2). No window is shown: the view's tables are made in a form whose
    /// handle is made and which is never shown, as Platform.Tests' TableViewTests do.
    /// </summary>
    public class PageBodyTests
    {
        [Fact]
        public void A_one_table_page_fills_the_page_with_the_table_bound_to_its_read()
        {
            WithWindow(Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))), (content, form) =>
            {
                TableView piles = Assert.IsType<TableView>(content.CreatePageBody(RebarXContent.PilesPage));
                form.Controls.Add(piles);
                IntPtr made = form.Handle;
                Assert.Equal(DockStyle.Fill, piles.Dock);
                Assert.Null(piles.Caption);
                Assert.False(piles.ShowsEmpty);
                Assert.Equal(Example.Rows()[PileTables.Piles].Length, Grid(piles).RowCount);
            });
        }

        [Fact]
        public void Cage_stacks_its_three_zone_tables_under_their_headings_in_a_page_that_scrolls()
        {
            WithWindow(Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))), (content, form) =>
            {
                Panel page = Assert.IsType<Panel>(content.CreatePageBody(RebarXContent.CagePage));
                form.Controls.Add(page);
                IntPtr made = form.Handle;
                Assert.Equal(DockStyle.Fill, page.Dock);
                Assert.True(page.AutoScroll);

                TableLayoutPanel stack = Assert.IsType<TableLayoutPanel>(Assert.Single(page.Controls.Cast<Control>()));
                Assert.True(stack.AutoSize);
                Assert.Equal(DockStyle.Top, stack.Dock);
                TableView[] views = Enumerable.Range(0, 3).Select(row => Assert.IsType<TableView>(stack.GetControlFromPosition(0, row))).ToArray();
                Assert.Equal(new[] { "Longitudinal", "Spiral", "Rings" }, views.Select(v => v.Caption));
                Assert.Equal(new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings }.Select(t => Example.Rows()[t].Length),
                             views.Select(v => Grid(v).RowCount));
                foreach (TableView view in views)
                {
                    // Each as high as its rows and as wide as the page (the owner's fix, #310 -7881554240).
                    Assert.True(view.AutoSize);
                    Assert.Equal(AutoSizeMode.GrowAndShrink, view.AutoSizeMode);
                    Assert.Equal(DockStyle.None, view.Dock);
                    Assert.Equal(AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top, view.Anchor);
                    Assert.False(view.ShowsEmpty);
                }
            });
        }

        [Fact]
        public void The_pages_show_the_values_the_reading_derives_in_italics()
        {
            // #986: Cage's zones with their From and To; a type's blank Cover and Pile count from Settings and Piles.
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, null, 18000, null));
            WithWindow(Reader.Of(RebarXTables.All.Select(t => t == RebarXTables.PileTypes ? types : Example.Table(t.TableId))), (content, form) =>
            {
                Panel page = Assert.IsType<Panel>(content.CreatePageBody(RebarXContent.CagePage));
                form.Controls.Add(page);
                IntPtr made = form.Handle;
                TableLayoutPanel stack = Assert.IsType<TableLayoutPanel>(Assert.Single(page.Controls.Cast<Control>()));
                PileProject project = PileInput.Read(Example.Workbook()).Project;
                var zones = new IReadOnlyList<PileZoneRow>[] { project.Longitudinal, project.Spiral, project.Rings };
                for (int t = 0; t < 3; t++)
                {
                    DataGridView grid = Grid(Assert.IsType<TableView>(stack.GetControlFromPosition(0, t)));
                    for (int i = 0; i < grid.RowCount; i++)
                    {
                        PileZoneRow zone = zones[t].Single(z => z.Row == i);
                        Assert.Equal(CellValue.FromNumber(zone.From), grid.Rows[i].Cells[PileTables.From].Value);
                        Assert.Equal(CellValue.FromNumber(zone.To), grid.Rows[i].Cells[PileTables.To].Value);
                    }
                }

                TableView typesView = Assert.IsType<TableView>(content.CreatePageBody(RebarXContent.PileTypesPage));
                form.Controls.Add(typesView);
                DataGridViewRow p1 = Grid(typesView).Rows[0];
                Assert.Equal("75", p1.Cells[RebarXTables.HeaderOf(PileTables.Types, PileTables.Cover)].FormattedValue);
                Assert.Equal("24", p1.Cells[RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount)].FormattedValue);
            });
        }

        [Fact]
        public void A_table_the_workbook_does_not_hold_shows_its_headers_and_says_why()
        {
            WithWindow(Reader.Of(new[] { Example.Table(PileTables.Piles) }), (content, form) =>
            {
                TableView caps = Assert.IsType<TableView>(content.CreatePageBody(RebarXContent.PileCapsPage));
                form.Controls.Add(caps);
                IntPtr made = form.Handle;
                Assert.True(caps.ShowsEmpty);
                Assert.Equal(0, Grid(caps).RowCount);
                string words = RebarXContent.Unread(RebarXTables.PileCaps, ReadResult.Fail(WriteOutcome.Missing, null));
                // The empty state is the shell's; its words are a label in it, found through the controls alone.
                Assert.Contains(words, Descendants(caps).OfType<Label>().Select(l => l.Text));
            });
        }

        [Fact]
        public async Task The_press_reads_its_own_workbooks_tables_and_opens_the_tree()
        {
            var tables = new Tables();
            var shell = new Shell();
            var module = new RebarXModule();
            module.Initialize(new Host(shell, tables));
            var workbook = new WorkbookRef("wb-1", "Piles.xlsx");

            await module.RunEntryAsync(new EntryContext(RebarXModule.OpenCommand, workbook, IntPtr.Zero), CancellationToken.None);

            Assert.Same(workbook, Assert.Single(tables.Asked));
            Assert.Same(workbook, Assert.Single(shell.Opens).Workbook);
            using (IShellContent content = shell.Opens[0].Factory.Create(null))
            {
                WindowPage[] pages = content.Content.Groups.Single().Elements.Single().Pages.ToArray();
                Assert.DoesNotContain(pages, p => p.Id == RebarXContent.NoElementPage);
                Assert.Equal(RebarXContent.PileTypesPage, pages[0].Id);
            }
        }

        [Fact]
        public async Task A_press_with_no_workbook_never_asks_for_a_reader()
        {
            var tables = new Tables();
            var shell = new Shell();
            var module = new RebarXModule();
            module.Initialize(new Host(shell, tables));

            await module.RunEntryAsync(new EntryContext(RebarXModule.OpenCommand, null, IntPtr.Zero), CancellationToken.None);

            Assert.Empty(tables.Asked);
            using (IShellContent content = Assert.Single(shell.Opens).Factory.Create(null))
                Assert.Equal(RebarXContent.NoElementPage, content.Content.Groups.Single().Elements.Single().Pages.Single().Id);
        }

        // The grid under the view: TableView.Editor is the platform's own, so the test finds it among the controls.
        [Fact]
        public void Settings_shows_its_one_row_as_v26_s_three_sections_with_the_owner_s_placement()
        {
            // #1022: v26's sections (review-v26.html:599-613) and the owner's placement of four columns (#986 -7882466896).
            WithWindow(Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))), (content, form) =>
            {
                TableView settings = Assert.IsType<TableView>(content.CreatePageBody(RebarXContent.SettingsPage));
                form.Controls.Add(settings);
                IntPtr made = form.Handle;
                Assert.False(settings.ShowsEmpty);
                DataGridView table = Grid(settings);
                List<DataGridView> sections = Descendants(settings).OfType<DataGridView>().Where(g => g != table).ToList();
                Assert.Equal(new[] { "From the code", "Bars", "Project specs" }, sections.Select(g => g.AccessibleName));
                string H(string core) => RebarXTables.HeaderOf(PileTables.Settings, core);
                Assert.Equal(new[] { "Minimum lap", H(PileTables.MinClearSpacing), H(PileTables.LapClearSpacing), H(PileTables.SpiralEndTurns), H(PileTables.BarShapeReference) },
                             Column(sections[0]));
                Assert.Equal(new[]
                {
                    H(PileTables.StockLength), H(PileTables.LapLongitudinal), H(PileTables.LapSpiral), H(PileTables.LapRing),
                    H(PileTables.SizeChangeLapBar), H(PileTables.SizeChangeLapPosition), H(PileTables.AddedBarsStart),
                    H(PileTables.RingDistribution), H(PileTables.CutLengthRounding),
                }, Column(sections[1]));
                Assert.Equal(new[] { H(PileTables.Cover), H(PileTables.Embedment), H(PileTables.KeyPlanPiles), H(PileTables.Projection) },
                             Column(sections[2]));
                // The values are the table's one row's: the stock length as the grid shows it, with its unit.
                int stock = table.Columns[H(PileTables.StockLength)].Index;
                Assert.Equal(table.Rows[0].Cells[stock].FormattedValue, sections[1].Rows[0].Cells["Value"].Value);
                Assert.Equal("mm", sections[1].Rows[0].Cells["Unit"].Value);
                Assert.Equal("The supplier", sections[1].Rows[0].Cells["Source"].Value);
                // The fixed row is the schedule's own minimum lap (K-03).
                Assert.Equal(PilePreferences.MinimumLap.ToString(System.Globalization.CultureInfo.InvariantCulture), sections[0].Rows[0].Cells["Value"].Value);
            });
        }

        [Fact]
        public void A_blank_Settings_option_shows_the_choice_RebarX_takes_in_italics()
        {
            // #1022's review, MUST 1: the reading takes choice 0 for a blank option (PileInput.Option), so the record shows it.
            TableSnapshot blank = Example.Settings(Sheet.Row(12000, 60, 60, 60, 100, 75));
            var tables = RebarXTables.All.Select(t => t.TableId == PileTables.Settings ? blank : Example.Table(t.TableId));
            WithWindow(Reader.Of(tables), (content, form) =>
            {
                TableView settings = Assert.IsType<TableView>(content.CreatePageBody(RebarXContent.SettingsPage));
                form.Controls.Add(settings);
                IntPtr made = form.Handle;
                DataGridView table = Grid(settings);
                List<DataGridView> sections = Descendants(settings).OfType<DataGridView>().Where(g => g != table).ToList();
                int checkedOptions = 0;
                foreach (KeyValuePair<string, CellValue> option in RebarXTables.BlankChoices(PileTables.Settings))
                {
                    DataGridViewRow row = sections.SelectMany(g => g.Rows.Cast<DataGridViewRow>())
                                                  .Single(r => string.Equals(r.Cells["Column"].Value as string, option.Key, StringComparison.Ordinal));
                    DataGridViewCell value = row.Cells["Value"];
                    Assert.Equal(option.Value.ToString(), value.Value);
                    Assert.True(value.Style.Font.Italic, option.Key);
                    Assert.DoesNotContain(option.Value.ToString(), ((string)row.Cells["Unit"].Value).Split(new[] { " · " }, StringSplitOptions.None));
                    checkedOptions++;
                }
                Assert.True(checkedOptions >= 5);
            });
        }

        [Fact]
        public void Settings_words_are_in_sentence_case_and_show_no_internal_code()
        {
            // #1022 -7883720469: no rule id or issue number reaches users; the lines and Sources start with a capital.
            IEnumerable<string> words = RebarXSettings.Sections.SelectMany(s => new[] { s.Title, s.Description }
                .Concat(s.Rows.Select(r => r.Source)).Concat(s.Rows.Select(r => r.Label))).Where(w => w != null);
            foreach (string word in words)
            {
                Assert.DoesNotMatch(@"#\d|\b[A-Z]-\d\d\b|\bV-\d", word);
                Assert.True(char.IsUpper(word[0]), word);
            }
        }

        [Fact]
        public void Every_Settings_column_shows_once_in_the_sections()
        {
            List<string> shown = RebarXSettings.Sections.SelectMany(s => s.Rows).Where(r => !r.IsFixed).Select(r => r.Header).ToList();
            Assert.Equal(shown.Count, shown.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Equal(RebarXTables.Settings.Columns.Select(c => c.Header).OrderBy(h => h, StringComparer.Ordinal),
                         shown.OrderBy(h => h, StringComparer.Ordinal));
        }

        private static string[] Column(DataGridView grid) =>
            grid.Rows.Cast<DataGridViewRow>().Select(r => (string)r.Cells["Column"].Value).ToArray();

        private static DataGridView Grid(TableView view) => view.Controls.OfType<DataGridView>().Single();

        // RebarX's content over a window's view whose handle is never made, with a form, never shown, for the page's body.
        private static void WithWindow(ITableReader reader, Action<RebarXContent, Form> act)
        {
            using (var owner = new Form { ShowInTaskbar = false })
            using (var window = new ShellWindow(new WindowApi(), owner.Handle, 600, 400))
            using (var view = new WindowView(window, WindowTheme.Contrast(), new FrameApi()))
            using (var content = new RebarXContent(new Context(view), reader))
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(800, 400) })
                act(content, form);
        }

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }

        /// <summary>The window's side of RebarX's content, as the gallery's: its tables are the view's.</summary>
        private sealed class Context : IShellContext
        {
            private readonly WindowView _view;

            public Context(WindowView view)
            {
                _view = view;
            }

            public IWorkbookInfo Workbook => null;
            public IShellDispatcher Dispatcher => null;
            public IDialogs Dialogs => null;
            public IModuleLog Log => null;
            public void Redraw() { }
            public TableView CreateTable(TableSchema schema) => _view.CreateTable(schema);
        }

        /// <summary>A workbook's tables by id; a table it does not hold is missing.</summary>
        private sealed class Reader : ITableReader
        {
            private readonly Dictionary<string, TableSnapshot> _tables = new Dictionary<string, TableSnapshot>(StringComparer.Ordinal);

            public static Reader Of(IEnumerable<TableSnapshot> tables)
            {
                var reader = new Reader();
                foreach (TableSnapshot table in tables) reader._tables[table.TableId] = table;
                return reader;
            }

            public ReadResult Read(TableSchema schema)
            {
                TableSnapshot found;
                return _tables.TryGetValue(schema.TableId, out found) ? ReadResult.Of(found) : ReadResult.Fail(WriteOutcome.Missing, null);
            }
        }

        /// <summary>The host's tables: each workbook asked for, and a reader that holds the Piles table.</summary>
        private sealed class Tables : IWorkbookTables
        {
            public List<WorkbookRef> Asked { get; } = new List<WorkbookRef>();

            public ITableReader ReaderFor(WorkbookRef workbook)
            {
                Asked.Add(workbook);
                return Reader.Of(new[] { Example.Table(PileTables.Piles) });
            }
        }

        private sealed class Shell : IShell
        {
            public List<(IShellContentFactory Factory, WorkbookRef Workbook)> Opens { get; } = new List<(IShellContentFactory, WorkbookRef)>();

            public void OpenOrActivate(IShellContentFactory factory, WorkbookRef workbook) => Opens.Add((factory, workbook));
        }

        private sealed class Host : IModuleHost
        {
            private readonly IWorkbookTables _tables;

            public Host(IShell shell, IWorkbookTables tables)
            {
                Shell = shell;
                _tables = tables;
            }

            public IModuleLog Log => null;
            public IDialogs Dialogs => null;
            public IUiDispatcher Ui => null;
            public CancellationToken ShutdownToken => CancellationToken.None;
            public Version HostVersion { get; } = new Version(1, 0, 1, 0);
            public IShell Shell { get; }

            public bool TryGetService<T>(out T service) where T : class
            {
                service = _tables as T;
                return service != null;
            }
        }

        /// <summary>The window's native calls, none of which a window never shown makes.</summary>
        private sealed class WindowApi : IShellWindowApi
        {
            private static readonly MonitorInfo Screen = new MonitorInfo(new Rectangle(0, 0, 1920, 1080), new Rectangle(0, 0, 1920, 1040), 96, true);

            public int DpiOf(IntPtr hwnd) => 96;
            public bool TryGetPlacement(IntPtr hwnd, out Rectangle normal, out bool maximized)
            {
                normal = Rectangle.Empty;
                maximized = false;
                return false;
            }
            public bool SetPlacement(IntPtr hwnd, Rectangle normal) => true;
            public void SetBounds(IntPtr hwnd, Rectangle bounds) { }
            public IReadOnlyList<MonitorInfo> Monitors() => new[] { Screen };
            public MonitorInfo MonitorOf(IntPtr hwnd) => Screen;
            public Point PrimaryWorkAreaOrigin() => Point.Empty;
            public bool IsWindow(IntPtr hwnd) => true;
            public void Restore(IntPtr hwnd) { }
            public IntPtr Foreground() => IntPtr.Zero;
            public void Activate(IntPtr hwnd) { }
        }

        private sealed class FrameApi : IWindowFrameApi
        {
            public IntPtr DefWindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam) => IntPtr.Zero;
            public int ResizeFrameHeight(IntPtr hwnd) => 8;
            public int ResizeFrameWidth(IntPtr hwnd) => 8;
            public int ResizeCornerWidth(IntPtr hwnd) => 20;
            public bool IsMaximized(IntPtr hwnd) => false;
            public void FrameChanged(IntPtr hwnd) { }
            public bool SetEdgeColour(IntPtr hwnd, Color colour) => true;
            public void SystemCommand(IntPtr hwnd, int command) { }
            public void TrackNonClientLeave(IntPtr hwnd) { }
            public void SetExplorerLook(IntPtr hwnd, bool on, bool dark) { }
            public bool AnimatesClientArea() => false;
        }
    }
}
