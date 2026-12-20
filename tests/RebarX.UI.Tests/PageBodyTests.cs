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

        // Zones of two types, out of their No.'s order: a mark in another case and with spaces, a Length that is not a number,
        // a No. that is not one, and a Length past the cage limit, so every rule of the reading's From and To is met (#986).
        private static readonly object[][] MixedZones =
        {
            Sheet.Row("P2", 2, 4000, 10, 25),
            Sheet.Row("P1", 2, 8000, 10, 25),
            Sheet.Row(" p1 ", 1, 10000, 20, 25),
            Sheet.Row("P2", 1, "abc", 10, 25),
            Sheet.Row("P2", "x", 3000, 10, 25),
            Sheet.Row("P1", 3, PileTables.MaxCageLength, 10, 25),
            Sheet.Row("P1", 4, 2000, 10, 25),
        };

        [Theory]
        [InlineData(PileTables.Longitudinal, 0)]
        [InlineData(PileTables.Spiral, 1)]
        [InlineData(PileTables.Rings, 2)]
        public void Each_zone_table_shows_the_From_and_To_the_reading_gives_the_core_after_its_Length(string table, int place)
        {
            TableSnapshot zones = Sheet.Read(RebarXTables.Find(table), MixedZones);
            IReadOnlyList<PileZoneRow> read = ZonesOf(PileInput.Read(Example.Workbook(zones)).Project, table);
            WithWindow(Reader.Of(RebarXTables.All.Select(t => t.TableId == table ? zones : Example.Table(t.TableId))), (content, form) =>
            {
                Panel page = Assert.IsType<Panel>(content.CreatePageBody(RebarXContent.CagePage));
                form.Controls.Add(page);
                IntPtr made = form.Handle;
                var stack = (TableLayoutPanel)page.Controls[0];
                DataGridView grid = Grid((TableView)stack.GetControlFromPosition(0, place));

                string length = RebarXTables.HeaderOf(table, RebarXTables.Length);
                List<string> order = grid.Columns.Cast<DataGridViewColumn>().OrderBy(c => c.DisplayIndex).Select(c => c.Name).ToList();
                Assert.Equal(new[] { length, PileTables.From, PileTables.To }, order.Skip(order.IndexOf(length)).Take(3));
                Assert.True(grid.Columns[PileTables.From].ReadOnly);

                Assert.Equal(MixedZones.Length, grid.RowCount);
                for (int i = 0; i < grid.RowCount; i++)
                {
                    PileZoneRow zone = read.Single(z => z.Row == i);
                    Assert.Equal(Shown(zone.From), grid.Rows[i].Cells[PileTables.From].Value);
                    Assert.Equal(Shown(zone.To), grid.Rows[i].Cells[PileTables.To].Value);
                }
                // The rules, by hand, on these rows: P1's zones run 0-10000-18000, the one past the limit starts at
                // 18000 and ends the chain nowhere, so No. 4 starts at 18000 too; P2's "abc" shows no To, and No. 2 starts at 0.
                Assert.Equal(new[] { 0d, 10000, 0, 0, 4000, 18000, 18000 }, Numbers(grid, PileTables.From));
                Assert.Equal(new double?[] { 4000, 18000, 10000, null, 7000, 18000 + PileTables.MaxCageLength, 20000 },
                             Enumerable.Range(0, grid.RowCount).Select(i => Number(grid.Rows[i].Cells[PileTables.To].Value)));
            });
        }

        [Fact]
        public void A_blank_Cover_and_Pile_count_show_what_the_core_takes_and_typed_ones_stay()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes,
                Sheet.Row("P1", 1200, null, 18000, null),
                Sheet.Row("p1 ", 1200, 90, 18000, 7),
                Sheet.Row("P9", 900, null, 12000, null));
            WithWindow(Reader.Of(RebarXTables.All.Select(t => t.TableId == PileTables.Types ? types : Example.Table(t.TableId))), (content, form) =>
            {
                TableView view = Assert.IsType<TableView>(content.CreatePageBody(RebarXContent.PileTypesPage));
                form.Controls.Add(view);
                IntPtr made = form.Handle;
                DataGridView grid = Grid(view);
                string cover = RebarXTables.HeaderOf(PileTables.Types, PileTables.Cover);
                string count = RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount);

                // The example's Settings say 75 and its 24 piles are all P1's: the core takes the same (R1b).
                Assert.Equal("75", grid.Rows[0].Cells[cover].FormattedValue);
                Assert.Equal("24", grid.Rows[0].Cells[count].FormattedValue);
                Assert.Equal("90", grid.Rows[1].Cells[cover].FormattedValue);
                Assert.Equal("7", grid.Rows[1].Cells[count].FormattedValue);
                // A type no pile stands under shows no count: the core refuses its blank, so the window shows none.
                Assert.Equal("75", grid.Rows[2].Cells[cover].FormattedValue);
                Assert.Equal(string.Empty, grid.Rows[2].Cells[count].FormattedValue);
                // The table still holds the blanks.
                Assert.Equal(CellValue.Empty, grid.Rows[0].Cells[cover].Value);
            });
        }

        [Fact]
        public void Without_a_Settings_row_or_with_a_cover_that_is_not_a_number_a_blank_Cover_shows_nothing()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, null, 18000, null));
            object[] text = Example.SettingsRow();
            text[Array.FindIndex(RebarXTables.Settings.Columns.ToArray(), c => c.Header == RebarXTables.HeaderOf(PileTables.Settings, PileTables.Cover))] = "seventy";
            foreach (TableSnapshot settings in new[] { Sheet.Read(RebarXTables.Settings), Sheet.Read(RebarXTables.Settings, text) })
            {
                WithWindow(Reader.Of(new[] { types, settings, Example.Table(PileTables.Piles) }), (content, form) =>
                {
                    TableView view = Assert.IsType<TableView>(content.CreatePageBody(RebarXContent.PileTypesPage));
                    form.Controls.Add(view);
                    IntPtr made = form.Handle;
                    Assert.Equal(string.Empty, Grid(view).Rows[0].Cells[RebarXTables.HeaderOf(PileTables.Types, PileTables.Cover)].FormattedValue);
                    Assert.True(double.IsNaN(PileInput.Read(Sheet.Workbook(types, settings)).Project.Preferences.Cover));
                });
            }
        }

        [Fact]
        public void Only_a_zone_table_has_a_From_and_a_To()
        {
            Assert.Throws<ArgumentException>(() => PileDerivations.FromTo(PileTables.Types));
            Assert.Equal(2, PileDerivations.FromTo(PileTables.Rings).Count);
        }

        private static IReadOnlyList<PileZoneRow> ZonesOf(PileProject project, string table) =>
            table == PileTables.Longitudinal ? project.Longitudinal.Cast<PileZoneRow>().ToList()
            : table == PileTables.Spiral ? project.Spiral.Cast<PileZoneRow>().ToList()
            : project.Rings.Cast<PileZoneRow>().ToList();

        private static CellValue Shown(double value) => double.IsNaN(value) ? CellValue.Empty : CellValue.FromNumber(value);

        private static double? Number(object value) => value is CellValue && ((CellValue)value).Kind == CellKind.Number ? ((CellValue)value).Number : (double?)null;

        private static double[] Numbers(DataGridView grid, string column) =>
            Enumerable.Range(0, grid.RowCount).Select(i => Number(grid.Rows[i].Cells[column].Value) ?? double.NaN).ToArray();

        // The grid under the view: TableView.Editor is the platform's own, so the test finds it among the controls.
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
