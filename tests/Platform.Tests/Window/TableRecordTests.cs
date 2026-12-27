using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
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
    public partial class TableRecordTests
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

        // A read of a sheet whose table lacks the column named.
        private static TableSnapshot ReadWithout(string missing, params CellValue[][] rows)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Settings.TableId, Settings.DefaultName, TableSheetLayout.HeaderRow,
                      Settings.Columns.Select(c => c.Header).Where(h => h != missing).ToArray(), rows);
            return store.Read(Settings).Snapshot;
        }

        // A control's own Visible, set or not: the getter reads false for every control of a form never shown.
        private static bool VisibleSet(Control control) =>
            (bool)typeof(Control).GetMethod("GetState", BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(int) }, null)
                                 .Invoke(control, new object[] { 0x2 });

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

        // The choices as Unit lists them: each held whole, its dot held to it, so a line breaks only after a dot (#1504).
        private static string Listed(params string[] choices) =>
            string.Join((char)0xA0 + "· ", choices.Select(c => c.Replace(' ', (char)0xA0)));

        private static string Cell(TableView table, int section, int row, string column) =>
            table.Record.Grids[section].Rows[row].Cells[column].Value as string;

        /// <summary>
        /// A Source that follows the record's other values (<see cref="RecordRow.SourceOf"/>; RebarX's laps name the lap its
        /// grades give, #1132): from the row's values as read, again at each read, and the one given while there is no row.
        /// </summary>
        [Fact]
        public void A_Source_worked_out_from_the_row_follows_its_values()
        {
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(new[]
                {
                    new RecordSection("Bars", null, new[]
                    {
                        RecordRow.Column("Cover", "no note", value => "for " + value("Note")),
                        RecordRow.Column("Note", null),
                    }),
                });
                Made(table);
                CellValue[] Row(string note) => new[] { CellValue.FromNumber(12000), CellValue.Empty, CellValue.Empty, CellValue.FromText(note) };

                table.Bind(Read());
                Assert.Equal("no note", Cell(table, 0, 0, "Source"));
                table.Bind(Read(Row("x")));
                Assert.Equal("for x", Cell(table, 0, 0, "Source"));
                table.Bind(Read(Row("y")));
                Assert.Equal("for y", Cell(table, 0, 0, "Source"));
                Assert.Equal(string.Empty, Cell(table, 0, 1, "Source"));
                table.Bind(Read());
                Assert.Equal("no note", Cell(table, 0, 0, "Source"));
            });
        }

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
                // Only a value takes typing (#1319): the labels stay read-only.
                Assert.True(first.Columns[TableRecord.ColumnName].ReadOnly);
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
        public void A_value_wider_than_a_column_may_be_wraps_inside_the_record_and_the_record_opens()
        {
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(new[] { new RecordSection("Notes", null, new[] { RecordRow.Column("Note", null) }) });
                Made(table);
                var time = System.Diagnostics.Stopwatch.StartNew();
                table.Bind(Read(new[]
                {
                    CellValue.FromNumber(12000), CellValue.Empty, CellValue.Empty, CellValue.FromText(string.Join(" ", Enumerable.Repeat("WWWWWWW", 4000))),
                }));
                DataGridView grid = table.Record.Grids[0];
                Assert.True(grid.Columns[TableRecord.ValueName].Width <= table.Record.ClientSize.Width / 2);
                Assert.True(grid.Rows[0].Height > grid.RowTemplate.Height);
                // Asking Windows for a wrapping column's preferred width took 4.6 minutes here, with Excel waiting.
                Assert.True(time.Elapsed < TimeSpan.FromSeconds(20), time.Elapsed.ToString());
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
                Assert.Equal(Listed("Even", "Middle first"), Cell(table, 0, 1, TableRecord.UnitName));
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
                // A blank value draws no colour: its row's label carries it, and the same tooltip (#1054's gate, design).
                DataGridViewCell stockLabel = table.Record.Grids[1].Rows[0].Cells[TableRecord.ColumnName];
                Assert.Equal(error, stockLabel.Style.ForeColor);
                Assert.Equal(error, stockLabel.Style.SelectionForeColor);
                Assert.Equal(stock.ToolTipText, stockLabel.ToolTipText);
                // A value with no problem keeps the grid's colour: the colour is the cell's, not the row's.
                Assert.True(table.Record.Grids[1].Rows[1].Cells[TableRecord.ValueName].Style.ForeColor.IsEmpty);
                Assert.True(table.Record.Grids[1].Rows[1].Cells[TableRecord.ColumnName].Style.ForeColor.IsEmpty);
                Label problems = table.Record.ProblemsLabel;
                Assert.True(table.Record.ShowsProblems);
                Assert.Equal(error, problems.ForeColor);
                Assert.Equal(2, problems.Text.Split(new[] { Environment.NewLine }, StringSplitOptions.None).Length);
                // A clean read clears them.
                table.Bind(OneRow());
                Assert.False(table.Record.ShowsProblems);
                Assert.True(ring.Style.ForeColor.IsEmpty);
                Assert.Equal(string.Empty, stock.ToolTipText);
                Assert.True(stockLabel.Style.ForeColor.IsEmpty);
                Assert.Equal(string.Empty, stockLabel.ToolTipText);
            });
        }

        [Fact]
        public void A_second_row_s_problem_is_listed_and_never_colours_the_first_row_s_value()
        {
            // #1054's gate: the record shows the first row, so a problem of the second is that row's, as the grid places it.
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.Bind(Read(new[] { CellValue.FromNumber(12000), CellValue.Empty, CellValue.FromText("Even"), CellValue.Empty },
                                new[] { CellValue.Empty, CellValue.Empty, CellValue.FromText("Diagonal"), CellValue.Empty }));
                DataGridViewCell ring = table.Record.Grids[0].Rows[1].Cells[TableRecord.ValueName];
                DataGridViewCell stock = table.Record.Grids[1].Rows[0].Cells[TableRecord.ValueName];
                Assert.Equal("Even", ring.Value);
                Assert.True(ring.Style.ForeColor.IsEmpty);
                Assert.True(stock.Style.ForeColor.IsEmpty);
                Assert.True(table.Record.Grids[0].Rows[1].Cells[TableRecord.ColumnName].Style.ForeColor.IsEmpty);
                // Each keeps its own tooltip, the grid's for that cell.
                int ringColumn = table.Editor.Columns["Ring distribution"].Index;
                int stockColumn = table.Editor.Columns["Stock length"].Index;
                Assert.Equal(table.Editor.ToolTipOf(ringColumn, 0) ?? string.Empty, ring.ToolTipText);
                Assert.Equal(table.Editor.ToolTipOf(stockColumn, 0) ?? string.Empty, stock.ToolTipText);
                Assert.DoesNotContain("Diagonal", ring.ToolTipText);
                // The list says them both.
                Assert.Contains("Diagonal", table.Record.ProblemsLabel.Text);
                Assert.Contains("'Stock length'", table.Record.ProblemsLabel.Text);
            });
        }

        [Fact]
        public void A_missing_optional_column_is_a_warning_and_an_error_beside_it_wins()
        {
            // #1054's gate: the warning's colour and prefix, as the grid gives a missing optional column (#339).
            With(Light, (view, table) =>
            {
                TableEditorColours colours = TableEditorColours.For(Light);
                Assert.NotEqual(colours.Error, colours.Warning);
                table.ShowAsRecord(Sections);
                table.Bind(ReadWithout("Cover", new[] { CellValue.FromNumber(12000), CellValue.FromText("Even"), CellValue.Empty }));
                DataGridViewCell cover = table.Record.Grids[1].Rows[1].Cells[TableRecord.ValueName];
                DataGridViewCell ring = table.Record.Grids[0].Rows[1].Cells[TableRecord.ValueName];
                Label problems = table.Record.ProblemsLabel;
                Assert.Equal(colours.Warning.Value, cover.Style.ForeColor);
                Assert.StartsWith("Warning: ", cover.ToolTipText);
                Assert.Equal(colours.Warning.Value, problems.ForeColor);
                Assert.StartsWith("Warning: ", problems.Text);
                // With an error in the read, the list takes the error's colour; each value keeps its own role.
                table.Bind(ReadWithout("Cover", new[] { CellValue.FromNumber(12000), CellValue.FromText("Diagonal"), CellValue.Empty }));
                Assert.Equal(colours.Error.Value, problems.ForeColor);
                Assert.Equal(colours.Error.Value, ring.Style.ForeColor);
                Assert.Equal(colours.Warning.Value, cover.Style.ForeColor);
                Assert.Contains("Warning: ", problems.Text);
                Assert.Contains("Error: ", problems.Text);
            });
        }

        [Fact]
        public void A_problem_s_colour_follows_the_theme_and_a_contrast_theme_keeps_Windows_colours()
        {
            // #1054's gate: a theme switch recolours the problems; under a contrast theme none is coloured (#147 N4).
            CellValue[] bad = { CellValue.Empty, CellValue.Empty, CellValue.FromText("Diagonal"), CellValue.Empty };
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.Bind(Read(bad));
                DataGridViewCell ring = table.Record.Grids[0].Rows[1].Cells[TableRecord.ValueName];
                DataGridViewCell stockLabel = table.Record.Grids[1].Rows[0].Cells[TableRecord.ColumnName];
                Color dark = TableEditorColours.For(Dark).Error.Value;
                Assert.NotEqual(TableEditorColours.For(Light).Error.Value, dark);
                view.ApplyTheme(Dark);
                Assert.Equal(dark, ring.Style.ForeColor);
                Assert.Equal(dark, stockLabel.Style.ForeColor);
                Assert.Equal(dark, table.Record.ProblemsLabel.ForeColor);
                WindowTheme contrast = WindowTheme.Contrast();
                view.ApplyTheme(contrast);
                Assert.True(table.Editor.Colours.IsContrast);
                Assert.True(ring.Style.ForeColor.IsEmpty);
                Assert.True(ring.Style.SelectionForeColor.IsEmpty);
                Assert.True(stockLabel.Style.ForeColor.IsEmpty);
                Assert.Equal(contrast.Foreground, table.Record.ProblemsLabel.ForeColor);
            });
            With(WindowTheme.Contrast(), (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.Bind(Read(bad));
                Assert.True(table.Record.ShowsProblems);
                Assert.True(table.Record.Grids[0].Rows[1].Cells[TableRecord.ValueName].Style.ForeColor.IsEmpty);
            });
        }

        [Fact]
        public void A_fallback_s_italic_survives_a_DPI_change_at_the_new_size()
        {
            // #1054's gate: the grid disposes its own italic as the DPI changes; the record's value keeps one of its own.
            With(Light, (view, table) =>
            {
                table.SetFallback(new BlankFallback("Cover", row => CellValue.FromNumber(75), "The project's cover."));
                table.ShowAsRecord(Sections);
                table.Bind(OneRow());
                Made(table);
                table.ApplyDpi(192);
                DataGridViewCell cover = table.Record.Grids[1].Rows[1].Cells[TableRecord.ValueName];
                Font font = cover.Style.Font;
                Assert.True(font.Italic);
                Assert.True(font.Height > 0);
                Assert.Equal(table.Record.Grids[1].Font.Size, font.Size);
            });
        }

        [Fact]
        public void A_problem_on_no_value_such_as_a_second_row_is_listed_above_the_sections()
        {
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.ApplyDpi(96);
                Made(table);
                TableRecord record = table.Record;
                Label label = record.ProblemsLabel;
                table.Bind(OneRow());
                record.PerformLayout();
                Assert.False(VisibleSet(label));
                Assert.Equal(0, label.Height);
                int clean = record.ContentHeight, heading = record.Headings[0].Top;
                CellValue[] row = { CellValue.FromNumber(12000), CellValue.Empty, CellValue.FromText("Even"), CellValue.Empty };
                table.Bind(Read(row, row));
                record.PerformLayout();
                Assert.True(record.ShowsProblems);
                Assert.True(VisibleSet(label));
                Assert.StartsWith("Error: ", label.Text);
                // The list takes its words' height and the 8 px gap under it, and the first section its 22 px gap above
                // (TableRecord's GridGap and SectionGap): the sections move down by both.
                int words = TextRenderer.MeasureText(label.Text, label.Font, new Size(record.ClientSize.Width, int.MaxValue), TextFormatFlags.WordBreak).Height;
                Assert.True(words >= label.Font.Size);
                Assert.Equal(words + 8, label.Height);
                Assert.Equal(clean + label.Height + 22, record.ContentHeight);
                Assert.Equal(heading + label.Height + 22, record.Headings[0].Top);
            });
        }

        [Fact]
        public void While_the_table_loads_the_values_show_the_skeleton()
        {
            // #1022's review, MUST 3: never blank values with every choice listed.
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.ApplyDpi(96);
                Made(table);
                table.BeginLoading();
                Assert.True(table.Record.ShowsSkeleton);
                Assert.Equal(string.Empty, Cell(table, 0, 1, TableRecord.UnitName));
                int skeleton = TableEditorColours.For(Light).Skeleton.ToArgb();
                using (var bitmap = new Bitmap(900, 600))
                {
                    DataGridView grid = table.Record.Grids[1];
                    grid.DrawToBitmap(bitmap, new Rectangle(0, 0, grid.Width, grid.Height));
                    // The first Value cell, by the widths and heights: a grid not on screen gives no display rectangle.
                    int x = grid.Columns[TableRecord.ColumnName].Width + 12;
                    int y = grid.ColumnHeadersHeight + grid.Rows[0].Height / 2;
                    Assert.Equal(skeleton, bitmap.GetPixel(x, y).ToArgb());
                    // So is its Unit cell.
                    Assert.Equal(skeleton, bitmap.GetPixel(x + grid.Columns[TableRecord.ValueName].Width, y).ToArgb());
                }
                using (var bitmap = new Bitmap(900, 600))
                {
                    // Only a value the table holds: never a row's label, nor a fixed row, whose value is known.
                    DataGridView grid = table.Record.Grids[0];
                    grid.DrawToBitmap(bitmap, new Rectangle(0, 0, grid.Width, grid.Height));
                    int x = grid.Columns[TableRecord.ColumnName].Width + 12;
                    int fixedRow = grid.ColumnHeadersHeight + grid.Rows[0].Height / 2;
                    int ringRow = grid.ColumnHeadersHeight + grid.Rows[0].Height + grid.Rows[1].Height / 2;
                    Assert.NotEqual(skeleton, bitmap.GetPixel(x, fixedRow).ToArgb());
                    Assert.Equal(skeleton, bitmap.GetPixel(x, ringRow).ToArgb());
                    Assert.NotEqual(skeleton, bitmap.GetPixel(12, ringRow).ToArgb());
                }
                // Value and Unit leave room for a block four bars long, 8 + 16 * 4 + 8 px at 96 DPI, though they are blank.
                foreach (DataGridView grid in table.Record.Grids)
                {
                    Assert.True(grid.Columns[TableRecord.ValueName].Width >= 80, grid.Name);
                    Assert.True(grid.Columns[TableRecord.UnitName].Width >= 80, grid.Name);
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
                // A turn down moves the page down, by Windows' lines a notch, each a row high, never past its end; a turn
                // up stops at the top.
                int lines = SystemInformation.MouseWheelScrollLines;
                int step = lines <= 0 ? record.ClientSize.Height : lines * table.Editor.RowTemplate.Height;
                Assert.Equal(Math.Min(most, step), record.WheelTarget(-120));
                Assert.Equal(most, record.WheelTarget(-120 * 100));
                Assert.Equal(0, record.WheelTarget(120));
                // The grid keeps no turn for itself, and passes it to the page.
                int? asked = null;
                record.ScrollTo = y => asked = y;
                Assert.True(((TableRecord.RecordGrid)record.Grids[0]).Turn(-120));
                Assert.Equal(Math.Min(most, step), asked);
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
        public void A_cell_above_the_page_scrolls_it_up_and_a_section_s_first_row_brings_its_heading()
        {
            // #1022's review, S5: scrolled to the end of a short page, a cell above it scrolls the page up to it.
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                Made(table);
                table.Bind(OneRow());
                // At the end of the page the two Bars rows should fill the viewport, even without a horizontal bar.
                DataGridView bars = table.Record.Grids[1];
                table.Parent.ClientSize = new Size(900, bars.Rows[0].Height + bars.Rows[1].Height);
                table.Parent.PerformLayout();
                TableRecord record = table.Record;
                // The page scrolled to its end (a page never shown does not scroll, so CellTarget is asked as if it were).
                int now = record.AutoScrollMinSize.Height - record.ClientSize.Height;
                Assert.Equal(0, record.AutoScrollPosition.Y);
                Assert.True(now > 0);
                // The first section's last row is above the page: the page scrolls up to its top.
                DataGridView code = record.Grids[0];
                code.CurrentCell = code.Rows[1].Cells[TableRecord.ValueName];
                int rowTop = code.Top + code.ColumnHeadersHeight + code.Rows[0].Height;
                Assert.True(rowTop < now);
                Assert.Equal(rowTop, record.CellTarget(code, now));
                // The last section's first row, at the page's top and so in view itself, brings its heading, above it.
                bars.CurrentCell = bars.Rows[0].Cells[TableRecord.ValueName];
                int barsTop = bars.Top + bars.ColumnHeadersHeight;
                Assert.True(bars.Rows[0].Height <= record.ClientSize.Height && barsTop <= now);
                Assert.Equal(record.Headings[1].Top, record.CellTarget(bars, barsTop));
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
        public void With_no_row_the_record_shows_the_read_s_problem_in_place_of_the_empty_state()
        {
            // #1054's gate: a Settings table emptied in Excel says why on the record, not the empty state's placeholder.
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.Bind(Read());
                Assert.False(table.ShowsEmpty);
                Assert.False(VisibleSet(table.EmptyStateControl));
                Assert.True(VisibleSet(table.Record));
                Assert.True(table.Record.ShowsProblems);
                Assert.Equal("Error: The table holds no row; it must hold exactly one.", table.Record.ProblemsLabel.Text);
                Assert.Equal(table.Record.ContentHeight, table.GetPreferredSize(new Size(900, 0)).Height);
                Assert.Equal(string.Empty, Cell(table, 1, 0, TableRecord.ValueName));
                // The choices all show when none is chosen.
                Assert.Equal(Listed("Even", "Ends first", "Middle first"), Cell(table, 0, 1, TableRecord.UnitName));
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
                Assert.Equal(TableEditorColours.For(Dark).Page, table.Record.Grids[0].BackgroundColor);
                // A dark pack's headers are drawn flat, with the edge under them (TableEditorColours.PaintHeaderEdge).
                Made(table);
                DataGridView grid = table.Record.Grids[0];
                Assert.False(grid.EnableHeadersVisualStyles);
                using (var bitmap = new Bitmap(grid.Width, grid.Height))
                {
                    grid.DrawToBitmap(bitmap, new Rectangle(0, 0, grid.Width, grid.Height));
                    Assert.Equal(TableEditorColours.For(Dark).HeaderEdge.Value.ToArgb(), bitmap.GetPixel(10, grid.ColumnHeadersHeight - 1).ToArgb());
                }
                int before = table.Record.ContentHeight;
                table.ApplyDpi(192);
                Assert.Equal(table.Editor.RowTemplate.Height, table.Record.Grids[0].Rows[0].Height);
                Font headers = table.Record.Grids[0].ColumnHeadersDefaultCellStyle.Font;
                Assert.Equal(("Segoe UI Semibold", 24f), (headers.Name, headers.Size)); // the grid's own, #1698
                table.ApplyDpi(192); // the same again keeps a font the headers can draw with (#1366)
                table.Record.Grids[0].ColumnHeadersDefaultCellStyle.Font.ToHfont();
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
                    DataGridViewColumn column = grid.Columns[TableRecord.ColumnName];
                    Assert.True(column.Width >= column.GetPreferredWidth(DataGridViewAutoSizeColumnMode.AllCells, true), grid.Name);
                    // A value that does not wrap, such as a number, stands whole on its line. Windows' preferred width of a
                    // wrapping one is a search whose answer differs between 32 and 64 bits, so its row's height is asked below.
                    foreach (DataGridViewCell cell in grid.Rows.Cast<DataGridViewRow>().Select(r => r.Cells[TableRecord.ValueName])
                                                              .Where(c => c.InheritedStyle.WrapMode != DataGridViewTriState.True))
                        Assert.True(cell.OwningColumn.Width >= cell.PreferredSize.Width, grid.Name + " " + cell.Value);
                    // A choice and a list of choices wrap, and their row holds every line of them (#1504).
                    foreach (DataGridViewRow row in grid.Rows)
                        Assert.True(row.Height >= row.GetPreferredHeight(row.Index, DataGridViewAutoSizeRowMode.AllCells, true), grid.Name + " " + row.Index);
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

        [Fact]
        public void Follow_ShowsTheSetAndEachChange_AndLetsGoOfTheViewWhenDisposedOrRepointed()
        {
            var first = new Findings();
            var second = new Findings();
            With(Light, (view, table) =>
            {
                table.Bind(OneRow());
                TableEditor grid = table.Controls.OfType<TableEditor>().Single();
                string header = Settings.Columns[0].Header;
                first.Current = Set(new mbi.platform.validation.Finding("Z-01", mbi.platform.validation.Severity.Error, "Too long.", null, null,
                    new[] { mbi.platform.TableEntities.Column(Settings.TableId, header) }, null, null));

                table.Follow(first);
                Assert.Equal(1, first.Handlers);
                Assert.Equal("Error: Too long.", grid.Columns[header].HeaderCell.ErrorText);

                first.Raise(Set());
                Assert.Equal(string.Empty, grid.Columns[header].HeaderCell.ErrorText);

                // Following another lets go of the first.
                table.Follow(second);
                Assert.Equal(0, first.Handlers);
                Assert.Equal(1, second.Handlers);

                table.Dispose();
                Assert.Equal(0, second.Handlers);
            });
        }

        [Fact]
        public void A_record_shows_the_module_s_findings_on_its_values_and_drops_them_with_the_set()
        {
            // #1484's gate, requirements SHOULD-1: a record hides the grid the marks are on, so it draws them itself.
            var findings = new Findings();
            With(Light, (view, table) =>
            {
                table.ShowAsRecord(Sections);
                table.Bind(OneRow());
                Color error = TableEditorColours.For(Light).Error.Value;
                Color warning = TableEditorColours.For(Light).Warning.Value;
                DataGridViewCell ring = table.Record.Grids[0].Rows[1].Cells[TableRecord.ValueName];
                DataGridViewCell stock = table.Record.Grids[1].Rows[0].Cells[TableRecord.ValueName];
                DataGridViewCell cover = table.Record.Grids[1].Rows[1].Cells[TableRecord.ValueName];
                DataGridViewCell coverLabel = table.Record.Grids[1].Rows[1].Cells[TableRecord.ColumnName];
                findings.Current = Set(
                    new mbi.platform.validation.Finding("Z-01", mbi.platform.validation.Severity.Error, "Stock too short.", null, null,
                        new[] { mbi.platform.TableEntities.Cell(Settings.TableId, "", "Stock length") }, null, null),
                    new mbi.platform.validation.Finding("Z-02", mbi.platform.validation.Severity.Warning, "Cover unusual.", null, null,
                        new[] { mbi.platform.TableEntities.Column(Settings.TableId, "Cover") }, null, null));

                table.Follow(findings);
                Assert.Equal(error, stock.Style.ForeColor);
                Assert.Contains("Error: Stock too short.", stock.ToolTipText);
                Assert.Equal(warning, cover.Style.ForeColor);
                Assert.Contains("Warning: Cover unusual.", cover.ToolTipText);
                Assert.Equal(cover.ToolTipText, coverLabel.ToolTipText);
                Assert.True(ring.Style.ForeColor.IsEmpty);

                // The next set lacks them: the record drops them at the change.
                findings.Raise(Set());
                Assert.True(stock.Style.ForeColor.IsEmpty);
                Assert.DoesNotContain("Stock too short.", stock.ToolTipText);
                Assert.True(cover.Style.ForeColor.IsEmpty);
                Assert.Equal(string.Empty, coverLabel.ToolTipText);
            });
        }

        private static mbi.platform.validation.FindingSet Set(params mbi.platform.validation.Finding[] findings) =>
            new mbi.platform.validation.FindingSet(findings, 0, null);

        private sealed class Findings : mbi.platform.validation.IFindingsView
        {
            private EventHandler<mbi.platform.validation.FindingsChanged> _changed;

            public mbi.platform.validation.FindingSet Current { get; set; } = mbi.platform.validation.FindingSet.Empty;

            public int Handlers => _changed?.GetInvocationList().Length ?? 0;

            public event EventHandler<mbi.platform.validation.FindingsChanged> Changed
            {
                add { _changed += value; }
                remove { _changed -= value; }
            }

            public void Raise(mbi.platform.validation.FindingSet next)
            {
                mbi.platform.validation.FindingSet previous = Current;
                Current = next;
                _changed?.Invoke(this, mbi.platform.validation.FindingsDiff.Compare(previous, next, new mbi.platform.editing.ModelChange[0]));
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
