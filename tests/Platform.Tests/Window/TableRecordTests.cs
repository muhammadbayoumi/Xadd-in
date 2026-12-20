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
    /// Value · Unit · Source, the values formatted as the table's grid formats them. No window is shown.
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
                RecordRow.Fixed("Minimum lap", "300", "mm", "ACI 318-19"),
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

        // The record's and its grids' handles, as a shown window has them: a cell's place and a scroll need them.
        private static void Made(TableView table)
        {
            IntPtr made = table.Record.Handle;
            foreach (DataGridView grid in table.Record.Grids) { IntPtr g = grid.Handle; }
            table.Record.PerformLayout();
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
                Assert.Equal(new[] { "Column", "Value", "Unit", "Source" },
                             first.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText));
                Assert.True(first.ReadOnly);
                Assert.Equal("From the code", first.AccessibleName);
                // A screen reader hears the line under the heading with the grid; the line is in the values' font.
                Assert.Equal("what the reference sets", first.AccessibleDescription);
                Assert.Equal(table.Editor.Font.Size, table.Record.Lines[0].Font.Size);
                Assert.False(table.Record.ShowsProblems);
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
        public void A_value_the_read_finds_wrong_is_coloured_says_why_and_is_listed_above_the_sections()
        {
            // #1022's review, MUST 2: a choice the column does not list and a blank required value never read as clean.
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.Bind(Read(new[] { CellValue.Empty, CellValue.Empty, CellValue.FromText("Diagonal"), CellValue.Empty }));
                Color error = TableEditorColours.For(Light).Error.Value;
                DataGridViewCell ring = table.Record.Grids[0].Rows[1].Cells[TableRecord.ValueName];
                DataGridViewCell stock = table.Record.Grids[1].Rows[0].Cells[TableRecord.ValueName];
                Assert.Equal(error, ring.Style.ForeColor);
                Assert.Equal(error, stock.Style.ForeColor);
                Assert.StartsWith("Error: ", ring.ToolTipText);
                Assert.Contains("Stock length", stock.ToolTipText);
                // A value with no problem keeps the grid's colour: the colour is the cell's, not the row's.
                Assert.True(table.Record.Grids[1].Rows[1].Cells[TableRecord.ValueName].Style.ForeColor.IsEmpty);
                Label problems = table.Record.ProblemsLabel;
                Assert.True(table.Record.ShowsProblems);
                Assert.Equal(error, problems.ForeColor);
                Assert.Equal(2, problems.Text.Split(new[] { Environment.NewLine }, StringSplitOptions.None).Length);
                // A clean read clears them.
                table.Bind(OneRow());
                Assert.False(table.Record.ShowsProblems);
                Assert.True(ring.Style.ForeColor.IsEmpty);
                Assert.Equal(string.Empty, stock.ToolTipText);
            });
        }

        [Fact]
        public void A_problem_on_no_value_such_as_a_second_row_is_listed_above_the_sections()
        {
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                CellValue[] row = { CellValue.FromNumber(12000), CellValue.Empty, CellValue.FromText("Even"), CellValue.Empty };
                table.Bind(Read(row, row));
                Assert.True(table.Record.ShowsProblems);
                Assert.StartsWith("Error: ", table.Record.ProblemsLabel.Text);
                Assert.True(table.Record.ContentHeight > table.Record.ProblemsLabel.Height);
            });
        }

        [Fact]
        public void While_the_table_loads_the_values_show_the_skeleton()
        {
            // #1022's review, MUST 3: never blank values with every choice listed.
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                Made(table);
                table.BeginLoading();
                Assert.True(table.Record.ShowsSkeleton);
                Assert.Equal(string.Empty, Cell(table, 0, 1, TableRecord.UnitName));
                using (var bitmap = new Bitmap(900, 600))
                {
                    DataGridView grid = table.Record.Grids[1];
                    grid.DrawToBitmap(bitmap, new Rectangle(0, 0, grid.Width, grid.Height));
                    // The first Value cell, by the widths and heights: a grid not on screen gives no display rectangle.
                    int x = grid.Columns[TableRecord.ColumnName].Width + 12;
                    int y = grid.ColumnHeadersHeight + grid.Rows[0].Height / 2;
                    Assert.Equal(TableEditorColours.For(Light).Skeleton.ToArgb(), bitmap.GetPixel(x, y).ToArgb());
                }
                table.Bind(OneRow());
                Assert.False(table.Record.ShowsSkeleton);
                Assert.Equal("ends first", Cell(table, 0, 1, TableRecord.ValueName));
            });
        }

        [Fact]
        public void The_wheel_over_a_section_scrolls_the_page_and_the_keyboard_s_cell_stays_in_view()
        {
            // #1022's review, S5 and S6. A page never shown does not scroll, so the targets are checked, and the gallery's
            // pictures show the scroll itself.
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                Made(table);
                table.Bind(OneRow());
                table.Parent.Size = new Size(900, 140);
                table.Parent.PerformLayout();
                TableRecord record = table.Record;
                Assert.True(record.ContentHeight > record.ClientSize.Height);
                int most = record.AutoScrollMinSize.Height - record.ClientSize.Height;
                // A turn down moves the page down, by Windows' lines a notch, never past its end; a turn up stops at the top.
                int down = record.WheelTarget(-120);
                Assert.InRange(down, 1, most);
                Assert.Equal(most, record.WheelTarget(-120 * 100));
                Assert.Equal(0, record.WheelTarget(120));
                // The grid keeps no turn for itself.
                Assert.True(((TableRecord.RecordGrid)record.Grids[0]).Turn(-120));
                // The last section's last row, made current below the fold, asks the page to scroll it into view.
                DataGridView last = record.Grids[1];
                last.CurrentCell = last.Rows[1].Cells[TableRecord.ValueName];
                int? target = record.CellTarget(last);
                Assert.True(target.HasValue);
                Assert.Equal(last.Bottom - record.ClientSize.Height, target.Value);
                // On a page tall enough, a row in view asks nothing.
                table.Parent.Size = new Size(900, 600);
                table.Parent.PerformLayout();
                DataGridView first = record.Grids[0];
                first.CurrentCell = first.Rows[0].Cells[TableRecord.ValueName];
                Assert.Null(record.CellTarget(first));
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
                Assert.Equal("ACI 318-19", Cell(table, 0, 0, TableRecord.SourceName));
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
