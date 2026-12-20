using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// A one-row table shown as its record (TableView.ShowAsRecord; R4 step 1b part 2, #1022): sections of rows Column ·
    /// Value · Unit or other choices · Source, the values formatted as the table's grid formats them. No window is shown.
    /// </summary>
    public class TableRecordTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);
        private static readonly WindowTheme Dark = WindowTheme.From(PackRegistry.ClayDark);

        private static readonly TableSchema Settings = new TableSchema("settings", "Settings", new string[0], new[]
        {
            new ColumnSpec("Stock length", ColumnType.Number, true, unit: "mm"),
            new ColumnSpec("Cover", ColumnType.Number, false, unit: "mm"),
            new ColumnSpec("Ring distribution", ColumnType.Choice, false, choices: new[] { "Even", "Ends first", "Middle first" }),
            new ColumnSpec("Note", ColumnType.Text, false),
        }, new TableSheetLayout("Settings"));

        private static readonly RecordSection[] Sections =
        {
            new RecordSection("From the code", "what the reference sets", new[]
            {
                RecordRow.Fixed("Minimum lap", "300", "mm", "K-03"),
                RecordRow.Column("Ring distribution", null),
            }),
            new RecordSection("Bars", null, new[]
            {
                RecordRow.Column("stock length", "the supplier"),
                RecordRow.Column("Cover", null),
            }),
        };

        private static TableSnapshot Read(params CellValue[][] rows)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Settings.TableId, Settings.DefaultName, TableSheetLayout.HeaderRow, Settings.Columns.Select(c => c.Header).ToArray(), rows);
            return store.Read(Settings).Snapshot;
        }

        private static TableSnapshot OneRow() => Read(new[]
        {
            CellValue.FromNumber(12000), CellValue.Empty, CellValue.FromText("ends first"), CellValue.FromText("x"),
        });

        private static void With(WindowTheme theme, Action<WindowView, TableView> act) => With(theme, (view, table, api) => act(view, table));

        private static void With(WindowTheme theme, Action<WindowView, TableView, FakeControlThemeApi> act)
        {
            var api = new FakeControlThemeApi();
            using (var window = new TestWindow())
            using (var view = new WindowView(window, theme, new DrawnFrameTests.FakeApi(), api))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                TableView table = view.CreateTable(Settings);
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 600) })
                {
                    table.Dock = DockStyle.Fill;
                    form.Controls.Add(table);
                    IntPtr made = form.Handle;
                    act(view, table, api);
                }
            }
        }

        private static string Cell(TableView table, int section, int row, string column) =>
            table.Record.Grids[section].Rows[row].Cells[column].Value as string;

        [Fact]
        public void The_record_shows_each_section_s_heading_line_and_rows_with_the_four_columns()
        {
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.Bind(OneRow());
                Assert.False(table.ShowsEmpty);
                Assert.Same(table, table.Record.Parent);
                Assert.Equal(new[] { "From the code", "Bars" }, table.Record.Headings.Select(h => h.Text));
                DataGridView first = table.Record.Grids[0];
                Assert.Equal(new[] { "Column", "Value", "Unit or other choices", "Source" },
                             first.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText));
                Assert.True(first.ReadOnly);
                Assert.Equal("From the code", first.AccessibleName);
                // The row's Column cell is the schema's header, in its own spelling, whatever case the module wrote it in.
                Assert.Equal("Stock length", Cell(table, 1, 0, TableRecord.ColumnName));
                Assert.Equal("the supplier", Cell(table, 1, 0, TableRecord.SourceName));
                Assert.Equal("mm", Cell(table, 1, 0, TableRecord.UnitName));
            });
        }

        [Fact]
        public void Values_are_formatted_as_the_table_s_grid_formats_them()
        {
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.Bind(OneRow());
                int stock = table.Editor.Columns["Stock length"].Index;
                string grid = table.Editor.FormatCell(stock, 0, table.Editor.Rows[0].Cells[stock].Value, new DataGridViewCellStyle()).Value as string;
                Assert.Equal(grid, Cell(table, 1, 0, TableRecord.ValueName));
                Assert.Equal(DataGridViewContentAlignment.MiddleRight, table.Record.Grids[1].Rows[0].Cells[TableRecord.ValueName].Style.Alignment);
                // A choice shows as the grid shows it, and its Unit cell lists the other choices, matched ignoring case.
                Assert.Equal("ends first", Cell(table, 0, 1, TableRecord.ValueName));
                Assert.Equal("Even · Middle first", Cell(table, 0, 1, TableRecord.UnitName));
                // A blank number shows blank, with its unit.
                Assert.Equal(string.Empty, Cell(table, 1, 1, TableRecord.ValueName));
                Assert.Equal("mm", Cell(table, 1, 1, TableRecord.UnitName));
            });
        }

        [Fact]
        public void A_blank_value_with_a_fallback_shows_it_in_italics_with_its_description()
        {
            With(Light, (view, table) =>
            {
                table.SetFallback(new BlankFallback("Cover", row => CellValue.FromNumber(75), "The project's cover."));
                table.ShowAsRecord(Sections);
                table.Bind(OneRow());
                DataGridViewCell cover = table.Record.Grids[1].Rows[1].Cells[TableRecord.ValueName];
                Assert.Equal("75", cover.Value);
                Assert.True(cover.Style.Font.Italic);
                Assert.Contains("The project's cover.", cover.ToolTipText);
                // A value of its own is upright.
                Assert.Null(table.Record.Grids[1].Rows[0].Cells[TableRecord.ValueName].Style.Font);
            });
        }

        [Fact]
        public void A_fixed_row_shows_what_the_module_gives()
        {
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.Bind(OneRow());
                Assert.Equal("Minimum lap", Cell(table, 0, 0, TableRecord.ColumnName));
                Assert.Equal("300", Cell(table, 0, 0, TableRecord.ValueName));
                Assert.Equal("mm", Cell(table, 0, 0, TableRecord.UnitName));
                Assert.Equal("K-03", Cell(table, 0, 0, TableRecord.SourceName));
            });
        }

        [Fact]
        public void With_no_row_the_empty_state_shows_in_place_of_the_record()
        {
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.Bind(Read());
                Assert.True(table.ShowsEmpty);
                Assert.Equal(string.Empty, Cell(table, 1, 0, TableRecord.ValueName));
                // The choices all show when none is chosen.
                Assert.Equal("Even · Ends first · Middle first", Cell(table, 0, 1, TableRecord.UnitName));
                table.Bind(OneRow());
                Assert.False(table.ShowsEmpty);
                Assert.Equal("ends first", Cell(table, 0, 1, TableRecord.ValueName));
            });
        }

        [Fact]
        public void The_record_follows_the_window_s_theme_and_DPI()
        {
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.Bind(OneRow());
                view.ApplyTheme(Dark);
                Assert.Equal(Dark.Background, table.Record.BackColor);
                Assert.Equal(Dark.Foreground, table.Record.Headings[0].ForeColor);
                Assert.Equal(TableEditorColours.For(Dark).Background, table.Record.Grids[0].BackgroundColor);
                int before = table.Record.ContentHeight;
                table.ApplyDpi(192);
                Assert.Equal(table.Editor.RowTemplate.Height, table.Record.Grids[0].Rows[0].Height);
                Assert.True(table.Record.ContentHeight > before);
                Assert.Equal(table.Record.ContentHeight, table.GetPreferredSize(new Size(900, 0)).Height);
            });
        }

        [Fact]
        public void Each_column_fits_its_longest_value_and_no_cell_reads_as_selected()
        {
            // #1022's pictures: a choice was cut ("Fro...") when the columns were fitted before the values came, and
            // Windows' first current cell read as a choice the user made.
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                IntPtr made = table.Record.Handle;
                foreach (DataGridView grid in table.Record.Grids) { IntPtr g = grid.Handle; }
                table.Bind(OneRow());
                foreach (DataGridView grid in table.Record.Grids)
                {
                    foreach (string name in new[] { TableRecord.ColumnName, TableRecord.ValueName, TableRecord.UnitName })
                    {
                        DataGridViewColumn column = grid.Columns[name];
                        Assert.True(column.Width >= column.GetPreferredWidth(DataGridViewAutoSizeColumnMode.AllCells, true), grid.Name + " " + name);
                    }
                    // The sections' columns line up.
                    Assert.Equal(table.Record.Grids[0].Columns[TableRecord.ValueName].Width, grid.Columns[TableRecord.ValueName].Width);
                    Assert.Null(grid.CurrentCell);
                    Assert.Empty(grid.SelectedCells.Cast<DataGridViewCell>());
                }
            });
        }

        [Fact]
        public void A_dark_pack_asks_Windows_for_the_dark_scroll_bar_and_a_light_one_for_the_light()
        {
            With(Dark, (view, table, api) =>
            {
                table.ShowAsRecord(Sections);
                IntPtr made = table.Record.Handle;
                Assert.Contains((made, true), api.Parts);
                api.Parts.Clear();
                view.ApplyTheme(Light);
                Assert.Contains((made, false), api.Parts);
            });
        }

        [Fact]
        public void The_sections_are_checked_against_the_table()
        {
            With(Light, (view, table) =>
            {
                Assert.Throws<ArgumentNullException>(() => table.ShowAsRecord(null));
                Assert.Throws<ArgumentException>(() => table.ShowAsRecord(new RecordSection[0]));
                Assert.Throws<ArgumentException>(() => table.ShowAsRecord(new[] { new RecordSection("A", null, new[] { RecordRow.Column("Nope", null) }) }));
                Assert.Throws<ArgumentException>(() => table.ShowAsRecord(new[]
                {
                    new RecordSection("A", null, new[] { RecordRow.Column("Cover", null) }),
                    new RecordSection("B", null, new[] { RecordRow.Column("cover", null) }),
                }));
                Assert.Null(table.Record);
                table.ShowAsRecord(Sections);
                Assert.Throws<InvalidOperationException>(() => table.ShowAsRecord(Sections));
            });
        }

        [Fact]
        public void A_section_and_a_row_refuse_what_they_cannot_show()
        {
            Assert.Throws<ArgumentException>(() => new RecordSection(" ", null, new[] { RecordRow.Column("Cover", null) }));
            Assert.Throws<ArgumentNullException>(() => new RecordSection("A", null, null));
            Assert.Throws<ArgumentException>(() => new RecordSection("A", null, new RecordRow[0]));
            Assert.Throws<ArgumentException>(() => new RecordSection("A", null, new RecordRow[] { null }));
            Assert.Throws<ArgumentException>(() => RecordRow.Column(" ", null));
            Assert.Throws<ArgumentException>(() => RecordRow.Fixed("", "1", null, null));
            Assert.Throws<ArgumentException>(() => RecordRow.Fixed("A", " ", null, null));
            Assert.Null(new RecordSection("A", "  ", new[] { RecordRow.Column("Cover", " ") }).Description);
            Assert.Null(RecordRow.Column("Cover", " ").Source);
        }

        private sealed class FakeControlThemeApi : IControlThemeApi
        {
            public readonly System.Collections.Generic.List<(IntPtr Handle, bool Dark)> Parts = new System.Collections.Generic.List<(IntPtr, bool)>();

            public void SetDarkParts(IntPtr hwnd, bool dark) => Parts.Add((hwnd, dark));

            public void SetDarkField(IntPtr hwnd, bool dark)
            {
            }
        }

        // A real hidden owner, never shown, as TableViewTests' window.
        private sealed class TestWindow : ShellWindow
        {
            private readonly Form _owner;

            public TestWindow() : this(new Form { ShowInTaskbar = false })
            {
            }

            private TestWindow(Form owner) : base(new Platform.Tests.Hosting.FakeShellWindowApi(), owner.Handle, 600, 400)
            {
                _owner = owner;
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing) _owner.Dispose();
            }

            protected override void ShowCore(IWin32Window owner)
            {
            }
        }
    }
}
