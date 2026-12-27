using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The TableEditor's read view (W-S7 part 1b, #147): its columns and the × after the key, a read shown and found again,
    /// numbers in the column's format, derived and italic values, a choice cell, the ×'s request and words, the skeleton,
    /// and the contrast-theme path. The scrolling and selection tests need a laid-out grid.
    /// </summary>
    // Table rows that were copied are remembered once for the whole process, so the classes that copy take turns (#2515).
    [Collection("Copies table rows")]
    public class TableEditorReadViewTests
    {
        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Type", ColumnType.Choice, true, choices: new[] { "P1", "P2" }),
            new ColumnSpec("Easting", ColumnType.Number, true, numberFormat: "#,##0.00"),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        private static readonly TableSchema Settings = new TableSchema("settings", "Settings", new string[0], new[]
        {
            new ColumnSpec("Cover", ColumnType.Number, false),
        }, new TableSheetLayout("Settings"));

        private static CellValue T(string s) => CellValue.FromText(s);

        private static CellValue N(double d) => CellValue.FromNumber(d);

        private static TableSnapshot Read(TableSchema schema, params CellValue[][] rows)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), rows);
            return store.Read(schema).Snapshot;
        }

        private static TableSnapshot PilesRead() => Read(Piles,
            new[] { T("A-01"), T("P1"), N(512340.5), N(12) },
            new[] { T("A-02"), T("P9"), N(1234.5), CellValue.Empty },
            new[] { T("B-01"), T("P2"), N(7), N(14.25) });

        /// <summary>
        /// An editor in a form whose handle is made, never shown. A cell's data error is recorded and fails the test, so a
        /// broken cell can never fall back to WinForms' modal error box (#898).
        /// </summary>
        private static void With(TableSchema schema, Action<TestEditor> act, bool contrast = false)
        {
            TableEditorColours colours = contrast ? TableEditorColours.Contrast() : TableEditorColours.From(PackRegistry.ClayLight);
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 400) })
            using (var editor = new TestEditor(schema, colours) { Dock = DockStyle.Fill })
            {
                editor.NumberFormat = new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };
                form.Controls.Add(editor);
                IntPtr unused = form.Handle;
                act(editor);
                Assert.Empty(editor.DataErrors);
            }
        }

        private sealed class TestEditor : TableEditor
        {
            public TestEditor(TableSchema schema, TableEditorColours colours) : base(schema, colours)
            {
                DataError += (s, e) =>
                {
                    DataErrors.Add(e.Exception);
                    e.ThrowException = false;
                };
            }

            /// <summary>The data errors the grid raised; any one fails the test.</summary>
            public List<Exception> DataErrors { get; } = new List<Exception>();

            public void ClickCell(int column, int row) => OnCellContentClick(new DataGridViewCellEventArgs(column, row));

            public void RightClickHeader(int column) =>
                OnCellMouseUp(new DataGridViewCellMouseEventArgs(column, -1, 8, 8, new MouseEventArgs(MouseButtons.Right, 1, 8, 8, 0)));

            /// <summary>The tooltip Windows shows on a cell: the cell's own words, or <c>null</c> for none.</summary>
            public string Tip(int column, int row)
            {
                string tip = Rows[row].Cells[column].ToolTipText;
                return tip.Length == 0 ? null : tip;
            }

            /// <summary>The style a cell is drawn in once the editor has formatted it.</summary>
            public DataGridViewCellStyle Style(int row, string column)
            {
                DataGridViewCell cell = Rows[row].Cells[column];
                return FormatCell(cell.ColumnIndex, row, cell.Value, new DataGridViewCellStyle(cell.InheritedStyle)).CellStyle;
            }

            public string Shows(int row, string column) => (string)Rows[row].Cells[column].FormattedValue;
        }

        private static List<string> OnScreen(TableEditor editor) =>
            editor.Columns.Cast<DataGridViewColumn>().OrderBy(c => c.DisplayIndex).Select(c => c.Name).ToList();

        // A long name was wider than the grid (#1850). A previously scrollable table then threw on Restore (#1859).
        [Theory]
        [InlineData(600, 144, 45, false)]
        [InlineData(600, 144, 45, true)]
        [InlineData(900, 96, 300, false)]
        [InlineData(900, 96, 300, true)]
        public void A_long_pile_key_leaves_room_to_scroll_and_read_again(int width, int dpi, int length, bool shortFirst)
        {
            Sta.Run(() =>
            {
                using (var form = new Form { ShowInTaskbar = false, ClientSize = new Size(width, 360) })
                using (var grid = new TestEditor(Piles, TableEditorColours.From(PackRegistry.ClayLight)) { Dock = DockStyle.Fill })
                {
                    form.Controls.Add(grid);
                    form.Show();
                    grid.ApplyDpi(dpi);
                    string name = new string('W', length - 4) + "0142";
                    TableSnapshot data = Read(Piles, new[] { T(name), T("P1"), N(512340.5), N(12) });
                    grid.Bind(shortFirst ? PilesRead() : data);
                    grid.Bind(data);
                    Assert.True(grid.Columns["Pile"].Frozen);
                    Assert.InRange(grid.Columns["Pile"].Width, 1, grid.ClientSize.Width * 3 / 10);
                    Assert.Equal(name, grid.Shows(0, "Pile"));
                    grid.CurrentCell = grid.Rows[0].Cells["Length"];
                    Assert.True(grid.GetCellDisplayRectangle(grid.CurrentCell.ColumnIndex, 0, true).Width > 0);
                    Assert.Empty(grid.DataErrors);
                }
            });
        }

        [Fact]
        public void The_selected_pile_is_shown_whole_and_only_the_painted_name_is_shortened()
        {
            Sta.Run(() =>
            {
                using (var form = new Form { ShowInTaskbar = false, ClientSize = new Size(600, 360) })
                using (var table = new TableView(Piles, WindowTheme.From(PackRegistry.ClayLight), 144, null) { Dock = DockStyle.Fill })
                {
                    form.Controls.Add(table);
                    form.Show();
                    const string name = "TOWER-A-NORTH-FOUNDATION-PILE-GROUP-03-P-0142";
                    string other = new string('W', 296) + "0143";
                    table.Bind(Read(Piles,
                        new[] { T(name), T("P1"), N(12), N(7) },
                        new[] { T(other), T("P2"), N(14), N(9) },
                        new[] { T("P-3"), T("P1"), N(16), N(12) }));
                    TableEditor grid = table.Editor;
                    DataGridViewCell pile = grid.Rows[0].Cells["Pile"];
                    grid.CurrentCell = pile;
                    Application.DoEvents();
                    string painted = grid.KeyForPaint(pile, name, pile.InheritedStyle);
                    Assert.StartsWith("T", painted);
                    Assert.Contains("…", painted);
                    Assert.EndsWith("0142", painted);
                    Assert.Equal(name, pile.FormattedValue);
                    Assert.Equal(name, pile.AccessibilityObject.Value);
                    Assert.Equal(name, grid.GetClipboardContent().GetText());
                    Assert.True(grid.BeginEdit(false));
                    Assert.Equal(name, grid.EditingControl.Text);
                    grid.CancelEdit();
                    TextBox full = table.Controls.OfType<TextBox>().Single(t => t.Visible);
                    Assert.True(full.ReadOnly);
                    Assert.Equal(name, full.Text);
                    Assert.True(full.Top >= grid.Bottom);
                    grid.CurrentCell = grid.Rows[1].Cells["Length"];
                    Application.DoEvents();
                    Assert.Equal(other, full.Text);
                    Assert.True(full.Bottom <= table.ClientSize.Height);
                    Assert.True(full.GetLineFromCharIndex(other.Length - 1) > 0);
                    Assert.True(grid.CurrentRow.Displayed);
                    Assert.Equal(ScrollBars.Vertical, full.ScrollBars);
                    table.ApplyDpi(96);
                    table.ApplyTheme(WindowTheme.From(PackRegistry.ClayDark));
                    Application.DoEvents();
                    Assert.Equal(other, full.Text);
                    grid.CurrentCell = grid.Rows[2].Cells["Type"];
                    Application.DoEvents();
                    Assert.False(full.Visible);
                    table.Bind(PilesRead());
                    Application.DoEvents();
                    Assert.False(full.Visible);
                }
            });
        }

        [Fact]
        public void Pinning_is_reversible_and_the_view_keeps_the_scroll_position_when_read_again()
        {
            Sta.Run(() =>
            {
                using (var form = new Form { ShowInTaskbar = false, ClientSize = new Size(260, 320) })
                using (var grid = new TestEditor(Piles, TableEditorColours.From(PackRegistry.ClayLight)) { Dock = DockStyle.Fill })
                {
                    form.Controls.Add(grid);
                    form.Show();
                    grid.ApplyDpi(144);
                    TableSnapshot data = Read(Piles, new[] { T(new string('W', 300)), T("P1"), N(512340.5), N(12) });
                    grid.Bind(data);
                    var key = grid.Columns["Pile"];
                    grid.CurrentCell = grid.Rows[0].Cells["Length"];
                    int first = grid.FirstDisplayedScrollingColumnIndex;
                    Assert.True(first > grid.Columns["Type"].Index);
                    grid.Bind(data);
                    Assert.Equal(first, grid.FirstDisplayedScrollingColumnIndex);
                    Assert.True(grid.PrepareMenu(0));
                    ToolStripItem pin = grid.RowMenu.Items[2];
                    Assert.Equal("Unpin Pile", pin.Text);
                    pin.PerformClick();
                    Assert.False(key.Frozen);
                    grid.Bind(data);
                    Assert.False(key.Frozen);
                    grid.CurrentCell = grid.Rows[0].Cells["Length"];
                    Assert.True(grid.PrepareMenu(0));
                    Assert.Equal("Pin Pile", pin.Text);
                    pin.PerformClick();
                    Assert.True(key.Frozen);
                    Assert.Same(grid.Rows[0].Cells["Length"], grid.CurrentCell);
                    Assert.True(grid.GetCellDisplayRectangle(grid.CurrentCell.ColumnIndex, 0, true).Width > 0);
                    Assert.True(grid.GetCellDisplayRectangle(key.Index, 0, true).Width > 0);
                    form.ClientSize = new Size(900, 320);
                    Assert.Equal(270, key.Width);
                    form.ClientSize = new Size(500, 320);
                    Assert.Equal(150, key.Width);
                    key.Width = 750;
                    Assert.Equal(150, key.Width);
                    Assert.Empty(grid.DataErrors);
                }
            });
        }

        [Fact]
        public void Composite_keys_share_the_budget_and_the_header_menu_works_before_the_first_row()
        {
            var piles = new TableSchema("groups", "Groups", new[] { "Group", "Pile" }, new[]
            {
                new ColumnSpec("Group", ColumnType.Text, true),
                new ColumnSpec("Pile", ColumnType.Text, true),
                new ColumnSpec("Length", ColumnType.Number, false)
            }, new TableSheetLayout("Groups"));
            Sta.Run(() =>
            {
                using (var form = new Form { ShowInTaskbar = false, ClientSize = new Size(600, 360) })
                using (var grid = new TestEditor(piles, TableEditorColours.From(PackRegistry.ClayLight)) { Dock = DockStyle.Fill })
                {
                    form.Controls.Add(grid);
                    form.Show();
                    grid.ShowsRowMarks = true;
                    grid.RightClickHeader(0);
                    var pin = Assert.Single(grid.RowMenu.Items.Cast<ToolStripItem>().Where(i => i.Available));
                    Assert.Equal("Unpin Group, Pile", pin.Text);
                    pin.PerformClick();
                    grid.RowMenu.Close();
                    string longKey = new string('W', 300);
                    TableSnapshot data = Read(piles, new[] { T(longKey), T(longKey), N(12) });
                    grid.Bind(data);
                    var group = grid.Columns["Group"];
                    var pile = grid.Columns["Pile"];
                    Assert.False(group.Frozen || pile.Frozen);
                    grid.ApplyDpi(144);
                    Assert.Equal((grid.ClientSize.Width - grid.RowHeadersWidth) * 3 / 10, group.Width + pile.Width);
                    Assert.True(grid.PrepareMenu(0));
                    Assert.All(grid.RowMenu.Items.Cast<ToolStripItem>(), item => Assert.True(item.Available));
                    pin.PerformClick();
                    Assert.True(group.Frozen && pile.Frozen);
                    // A docked grid can briefly be narrower than its row header during layout.
                    grid.Dock = DockStyle.None;
                    grid.Width = grid.RowHeadersWidth - 1;
                    grid.Bind(data);
                    grid.Width = 600;
                    grid.CurrentCell = grid.Rows[0].Cells["Length"];
                    Assert.True(grid.GetCellDisplayRectangle(grid.CurrentCell.ColumnIndex, 0, true).Width > 0);
                    Assert.Empty(grid.DataErrors);
                }
            });
        }

        [Fact]
        public void The_delete_column_stands_at_the_row_s_end_and_the_key_stays_in_view()
        {
            With(Piles, editor =>
            {
                Assert.Equal(new[] { "Pile", "Type", "Easting", "Length", "mbi.delete" }, OnScreen(editor));
                Assert.False(editor.Columns["mbi.delete"].Frozen);
                Assert.True(editor.Columns["Pile"].Frozen);
                Assert.False(editor.Columns["Type"].Frozen);
            });
        }

        [Fact]
        public void A_table_shows_a_column_at_its_left_only_where_the_page_asks_and_it_has_keys()
        {
            // Concept v26 has one on Piles alone, 34 px wide (#1698 -7980693728, answer 1).
            With(Piles, editor =>
            {
                Assert.False(editor.RowHeadersVisible);
                editor.ShowsRowMarks = true;
                Assert.True(editor.RowHeadersVisible);
                Assert.Equal(34, editor.RowHeadersWidth);
                editor.ApplyDpi(144);
                Assert.Equal(51, editor.RowHeadersWidth);
                editor.ShowsRowMarks = false;
                Assert.False(editor.RowHeadersVisible);
            });
            With(Settings, editor =>
            {
                editor.ShowsRowMarks = true;
                Assert.False(editor.RowHeadersVisible);
            });
        }

        [Fact]
        public void A_table_without_keys_keeps_its_delete_last_unfrozen_and_shows_no_row_header()
        {
            With(Settings, editor =>
            {
                Assert.Equal(new[] { "Cover", "mbi.delete" }, OnScreen(editor));
                Assert.False(editor.Columns["mbi.delete"].Frozen);
                Assert.False(editor.RowHeadersVisible);
            });
        }

        [Fact]
        public void A_derived_column_comes_right_after_its_column_and_the_delete_stays_last()
        {
            With(Piles, editor =>
            {
                editor.AddDerived(new DerivedColumn("From", "Easting", rows => rows.Select(r => N(1)).ToList()));
                editor.AddDerived(new DerivedColumn("To", "Easting", rows => rows.Select(r => N(2)).ToList()));
                Assert.Equal(new[] { "Pile", "Type", "Easting", "From", "To", "Length", "mbi.delete" }, OnScreen(editor));
                Assert.True(editor.Columns["From"].ReadOnly);
                Assert.Throws<ArgumentException>(() => editor.AddDerived(new DerivedColumn("Easting", "Pile", rows => new CellValue[rows.Count])));
                Assert.Throws<ArgumentException>(() => editor.AddDerived(new DerivedColumn("Toe", "Nothing", rows => new CellValue[rows.Count])));
            });
        }

        [Fact]
        public void A_read_shows_its_rows_in_order_open_to_typing()
        {
            With(Piles, editor =>
            {
                editor.Bind(PilesRead());
                Assert.Equal(new[] { "A-01", "A-02", "B-01" }, editor.EditorRows.Select(r => r.Key));
                Assert.Same(editor.EditorRows[1], editor.FindRow("a-02"));
                Assert.Null(editor.FindRow("C-01"));
                // The input part (#147 part 2) opens the cells; only derived columns and the × stay closed.
                Assert.False(editor.ReadOnly);
                Assert.False(editor.IsLoading);
            });
        }

        [Fact]
        public void A_read_of_another_table_is_refused()
        {
            With(Piles, editor => Assert.Throws<ArgumentException>(() => editor.Bind(Read(Settings, new[] { N(50) }))));
        }

        [Fact]
        public void Numbers_take_the_column_s_format_and_Excel_s_separators_right_aligned_and_text_left()
        {
            With(Piles, editor =>
            {
                editor.Bind(PilesRead());
                Assert.Equal("512.340,50", editor.Shows(0, "Easting"));
                Assert.Equal("14,25", editor.Shows(2, "Length"));
                Assert.Equal("", editor.Shows(1, "Length"));
                Assert.Equal(DataGridViewContentAlignment.MiddleRight, editor.Style(0, "Easting").Alignment);
                Assert.Equal(DataGridViewContentAlignment.MiddleLeft, editor.Style(0, "Pile").Alignment);
            });
        }

        [Fact]
        public void A_choice_cell_shows_a_value_that_is_no_choice_as_text()
        {
            With(Piles, editor =>
            {
                editor.Bind(PilesRead());
                Assert.Equal("P9", editor.Rows[1].Cells["Type"].FormattedValue);
                Assert.Equal("P2", editor.Rows[2].Cells["Type"].FormattedValue);
            });
        }

        [Fact]
        public void A_derived_column_is_computed_from_the_rows_in_italics_with_its_words()
        {
            With(Piles, editor =>
            {
                editor.AddDerived(new DerivedColumn("Double", "Length",
                    rows => rows.Select(r => r["Length"].IsBlank ? CellValue.Empty : N(r["Length"].Number * 2)).ToList(),
                    "0.0", description: "Computed in the window"));
                editor.Bind(PilesRead());
                Assert.Equal("28,5", editor.Shows(2, "Double"));
                Assert.True(editor.Style(2, "Double").Font.Italic);
                Assert.False(editor.Style(2, "Length").Font.Italic);
                Assert.Equal("Computed in the window", editor.Tip(editor.Columns["Double"].Index, 2));
            });
        }

        [Fact]
        public void A_derived_column_that_gives_no_value_for_each_row_is_refused()
        {
            With(Piles, editor =>
            {
                editor.AddDerived(new DerivedColumn("Broken", "Length", rows => new CellValue[1]));
                Assert.Throws<InvalidOperationException>(() => editor.Bind(PilesRead()));
            });
        }

        [Fact]
        public void A_blank_cell_with_a_fallback_shows_it_in_italics_and_says_where_it_comes_from()
        {
            With(Piles, editor =>
            {
                editor.SetFallback(new BlankFallback("length", r => N(9), "From Preferences"));
                editor.Bind(PilesRead());
                int length = editor.Columns["Length"].Index;
                Assert.Equal("9", editor.Shows(1, "Length"));
                Assert.True(editor.Style(1, "Length").Font.Italic);
                Assert.Equal("From Preferences", editor.Tip(length, 1));
                Assert.Equal(CellValue.Empty, editor.EditorRows[1]["Length"]);
                Assert.Equal("12", editor.Shows(0, "Length"));
                Assert.False(editor.Style(0, "Length").Font.Italic);
                Assert.Null(editor.Tip(length, 0));
                Assert.Throws<ArgumentException>(() => editor.SetFallback(new BlankFallback("Toe", r => N(1), "words")));
            });
        }

        [Fact]
        public void The_delete_asks_for_its_row_and_names_it()
        {
            With(Piles, editor =>
            {
                editor.Bind(PilesRead());
                var asked = new List<TableEditorRow>();
                editor.DeleteRequested += (s, e) => asked.AddRange(e.Rows);
                int delete = editor.Columns["mbi.delete"].Index;
                editor.ClickCell(delete, 1);
                editor.ClickCell(editor.Columns["Pile"].Index, 0);
                Assert.Equal(new[] { editor.EditorRows[1] }, asked);
                Assert.Equal("Delete row A-02", editor.Tip(delete, 1));
            });
        }

        [Fact]
        public void A_table_of_one_row_keeps_its_row_and_says_why()
        {
            With(Settings, editor =>
            {
                editor.Bind(Read(Settings, new[] { N(50) }));
                editor.Words = new TableEditorWords { OneRowRule = "A settings table keeps its row." };
                bool asked = false;
                editor.DeleteRequested += (s, e) => asked = true;
                int delete = editor.Columns["mbi.delete"].Index;
                editor.ClickCell(delete, 0);
                Assert.False(asked);
                Assert.Equal("A settings table keeps its row.", editor.Tip(delete, 0));
            });
        }

        [Fact]
        public void A_header_s_tip_is_its_column_s_description()
        {
            With(Piles, editor =>
            {
                editor.SetTip("easting", new ColumnTip("Easting", "The pile's easting, in metres."));
                Assert.Equal("The pile's easting, in metres.", editor.Columns["Easting"].ToolTipText);
                editor.SetTip("Easting", null);
                Assert.Equal("", editor.Columns["Easting"].ToolTipText);
                Assert.Throws<ArgumentException>(() => editor.SetTip("Toe", null));
            });
        }

        [Fact]
        public void A_read_keeps_the_current_cell_on_the_same_row_found_by_its_key()
        {
            With(Piles, editor =>
            {
                editor.Bind(PilesRead());
                editor.CurrentCell = editor.Rows[1].Cells["Easting"];
                editor.Bind(Read(Piles,
                    new[] { T("B-01"), T("P2"), N(7), N(14.25) },
                    new[] { T("A-01"), T("P1"), N(512340.5), N(12) },
                    new[] { T("A-02"), T("P1"), N(1234.5), CellValue.Empty }));
                Assert.Equal(2, editor.CurrentCell.RowIndex);
                Assert.Equal(editor.Columns["Easting"].Index, editor.CurrentCell.ColumnIndex);
            });
        }

        [Fact]
        public void A_read_keeps_a_row_with_a_blank_key_by_its_sheet_row()
        {
            With(Piles, editor =>
            {
                editor.Bind(Read(Piles,
                    new[] { T("A-01"), T("P1"), N(1), N(1) },
                    new[] { CellValue.Empty, T("P1"), N(2), N(2) },
                    new[] { T("A-03"), T("P1"), N(3), N(3) }));
                editor.CurrentCell = editor.Rows[1].Cells["Length"];
                editor.Bind(Read(Piles,
                    new[] { T("A-01"), T("P1"), N(1), N(1) },
                    new[] { CellValue.Empty, T("P1"), N(5), N(5) },
                    new[] { T("A-03"), T("P1"), N(3), N(3) }));
                Assert.Equal(1, editor.CurrentCell.RowIndex);
                Assert.Equal(editor.Columns["Length"].Index, editor.CurrentCell.ColumnIndex);
            });
        }

        private static TableSnapshot Rows(params (string Key, double Easting, double Length)[] rows) => Read(Piles,
            rows.Select(r => new[] { r.Key == null ? CellValue.Empty : T(r.Key), T("P1"), N(r.Easting), N(r.Length) }).ToArray());

        private static void HalfTyped(TestEditor editor, int row, string text)
        {
            editor.CurrentCell = editor.Rows[row].Cells["Length"];
            Assert.True(editor.BeginEdit(true));
            editor.EditingControl.Text = text;
            editor.NotifyCurrentCellDirty(true);
        }

        [Fact]
        public void A_row_whose_key_was_cleared_in_the_workbook_stays_the_current_one()
        {
            With(Piles, editor =>
            {
                editor.Bind(Rows(("A", 1, 1), ("B", 2, 1), ("C", 3, 1), ("D", 4, 1)));
                HalfTyped(editor, 1, "9");
                editor.Bind(Rows(("A", 1, 1), (null, 2, 1), ("C", 3, 1), ("D", 4, 1)));
                Assert.Same(editor.Rows[1].Cells["Length"], editor.CurrentCell);
                Assert.True(editor.IsCurrentCellInEditMode);
                Assert.Equal("9", editor.EditingControl.Text);
            });
        }

        [Theory]
        [InlineData(1, 1)]
        [InlineData(3, 2)]
        public void A_row_that_left_the_table_gives_the_cursor_to_the_nearest_one(int left, int goes)
        {
            With(Piles, editor =>
            {
                var edits = 0;
                editor.CellEdited += (s, e) => edits++;
                var rows = new List<(string, double, double)> { ("A", 1, 1), ("B", 2, 1), ("C", 3, 1), ("D", 4, 1) };
                editor.Bind(Rows(rows.ToArray()));
                HalfTyped(editor, left, "9");
                rows.RemoveAt(left);
                editor.Bind(Rows(rows.ToArray()));
                Assert.Same(editor.Rows[goes].Cells["Length"], editor.CurrentCell);
                Assert.False(editor.IsCurrentCellInEditMode);
                Assert.Equal(N(1), editor.Rows[goes].Cells["Length"].Value);
                Assert.Equal(0, edits);
            });
        }

        [Fact]
        public void A_wait_stays_with_its_own_row_when_a_row_without_a_key_moves()
        {
            With(Piles, editor =>
            {
                editor.Bind(Rows(("A", 1, 1), (null, 2, 1), (null, 3, 1), ("D", 4, 1)));
                HalfTyped(editor, 1, "77");
                Assert.True(editor.EndEdit());
                editor.SetPending((TableEditorRow)editor.Rows[1].Tag, "Length", true);
                editor.Bind(Rows(("A", 1, 1), ("N", 8, 1), (null, 2, 1), (null, 3, 1), ("D", 4, 1)));
                Assert.Equal(new[] { 2 }, Enumerable.Range(0, 5).Where(r => editor.Rows[r].Cells["Length"].ToolTipText == "Waiting for Excel"));
                Assert.Equal(N(77), editor.Rows[2].Cells["Length"].Value);
                Assert.Same(editor.Rows[2].Cells["Length"], editor.CurrentCell);
            });
        }

        [Fact]
        public void A_name_two_rows_share_and_Excel_changed_in_one_of_them_moves_no_wait()
        {
            With(Piles, editor =>
            {
                editor.Bind(Rows(("A", 1, 1), ("B", 2, 1), ("B", 3, 1), ("D", 4, 1)));
                var waits = (TableEditorRow)editor.Rows[2].Tag;
                editor.SetPending(waits, "Length", true);
                // A row N inserted above the first B is told as that B's new name, since it stands in its place.
                Assert.Equal(0, editor.Rekey(new[] { new KeyChange("piles", "B", "N", waits.SheetRow - 1, 1) }));
                editor.Bind(Rows(("A", 1, 1), ("N", 8, 1), ("B", 2, 1), ("B", 3, 1), ("D", 4, 1)));
                Assert.Same(waits, editor.Rows[3].Tag);
                // The window's own new name goes to the row it was written in.
                Assert.Equal(1, editor.Rekey(new[] { new KeyChange("piles", "B", "E", waits.SheetRow, 2, true) }));
                Assert.Equal("E", waits.Key);
            });
        }

        [Fact]
        public void Loading_covers_the_grid_until_the_read_comes()
        {
            With(Piles, editor =>
            {
                editor.Bind(PilesRead());
                editor.BeginLoading();
                Assert.True(editor.IsLoading);
                Assert.Empty(editor.EditorRows);
                Assert.Equal(0, editor.Rows.Count);
                Assert.Equal(ScrollBars.None, editor.ScrollBars);
                editor.Bind(PilesRead());
                Assert.False(editor.IsLoading);
                Assert.Equal(ScrollBars.Both, editor.ScrollBars);
            });
        }

        [Fact]
        public void The_pack_s_colours_reach_the_grid_and_its_headers()
        {
            With(Piles, editor =>
            {
                TableEditorColours light = editor.Colours;
                Assert.Equal(light.Page, editor.BackgroundColor);
                Assert.Equal(light.Background, editor.DefaultCellStyle.BackColor);
                Assert.Equal(light.GridLine, editor.GridColor);
                Assert.Equal(light.Foreground, editor.DefaultCellStyle.ForeColor);
                Assert.False(editor.EnableHeadersVisualStyles);
                Assert.Equal(light.HeaderBack.Value, editor.ColumnHeadersDefaultCellStyle.BackColor);
                Assert.Equal(light.SelectionFill.Value, editor.DefaultCellStyle.SelectionBackColor);

                TableEditorColours dark = TableEditorColours.From(PackRegistry.ClayDark);
                editor.Colours = dark;
                Assert.Equal(dark.Page, editor.BackgroundColor);
                Assert.False(editor.EnableHeadersVisualStyles);
                Assert.Equal(dark.HeaderBack.Value, editor.ColumnHeadersDefaultCellStyle.BackColor);
                Assert.Equal(dark.HeaderFore.Value, editor.ColumnHeadersDefaultCellStyle.ForeColor);
                Assert.Throws<ArgumentNullException>(() => editor.Colours = null);
            });
        }

        [Fact]
        public void A_choice_column_is_a_drop_down_of_its_choices()
        {
            // #147 item 10: a choice column offers its list; another column is text.
            With(Piles, editor =>
            {
                var type = Assert.IsType<DataGridViewComboBoxColumn>(editor.Columns["Type"]);
                Assert.Equal(new object[] { "P1", "P2" }, type.Items.Cast<object>().ToArray());
                Assert.IsType<TableChoiceCell>(type.CellTemplate);
                Assert.IsType<DataGridViewTextBoxColumn>(editor.Columns["Easting"]);
            });
        }

        [Fact]
        public void A_read_keeps_the_current_cell_on_the_second_blank_key_row_by_its_sheet_row()
        {
            // #147 N8: with two rows whose key is blank, the current one is found again by its sheet row, not as the first.
            TableSnapshot read = Read(Piles,
                new[] { T("A-01"), T("P1"), N(1), N(10) },
                new[] { CellValue.Empty, T("P1"), N(2), N(11) },
                new[] { CellValue.Empty, T("P2"), N(3), N(12) });
            With(Piles, editor =>
            {
                editor.Bind(read);
                editor.CurrentCell = editor.Rows[2].Cells["Length"];
                editor.Bind(read);
                Assert.Equal(2, editor.CurrentCell.RowIndex);
                Assert.Equal(editor.Columns["Length"].Index, editor.CurrentCell.ColumnIndex);
            });
        }

        [Fact]
        public void A_row_header_takes_the_row_s_colours_and_a_selected_one_keeps_them()
        {
            // #147 N3: a selected row's header keeps its colours, which are the row's own (#1698): v26 has no shaded strip there.
            With(Piles, editor =>
            {
                TableEditorColours dark = TableEditorColours.From(PackRegistry.ClayDark);
                editor.Colours = dark;
                DataGridViewCellStyle rows = editor.RowHeadersDefaultCellStyle;
                Assert.Equal(dark.Background, rows.BackColor);
                Assert.Equal(dark.Foreground, rows.ForeColor);
                Assert.Equal(dark.Background, rows.SelectionBackColor);
                Assert.Equal(dark.Foreground, rows.SelectionForeColor);
                Assert.Equal(dark.HeaderBack.Value, editor.ColumnHeadersDefaultCellStyle.SelectionBackColor);
            });
        }

        [Fact]
        public void A_fallback_that_gives_no_value_leaves_the_cell_plain_and_silent()
        {
            // #147 item 24: no value, so no italics and no words about where it comes from.
            With(Piles, editor =>
            {
                editor.SetFallback(new BlankFallback("Length", r => CellValue.Empty, "From Preferences"));
                editor.Bind(PilesRead());
                int length = editor.Columns["Length"].Index;
                Assert.Equal("", editor.Shows(1, "Length"));
                Assert.False(editor.Style(1, "Length").Font.Italic);
                Assert.Null(editor.Tip(length, 1));
            });
        }

        [Fact]
        public void The_cells_words_follow_a_change_of_words_and_of_fallback()
        {
            With(Settings, editor =>
            {
                editor.Bind(Read(Settings, new[] { N(50) }));
                int delete = editor.Columns["mbi.delete"].Index;
                editor.Words = new TableEditorWords { OneRowRule = "Kept." };
                Assert.Equal("Kept.", editor.Tip(delete, 0));
            });
            With(Piles, editor =>
            {
                editor.Bind(PilesRead());
                int length = editor.Columns["Length"].Index;
                Assert.Null(editor.Tip(length, 1));
                editor.SetFallback(new BlankFallback("Length", r => N(9), "From Preferences"));
                Assert.Equal("From Preferences", editor.Tip(length, 1));
                Assert.Null(editor.Tip(length, 0));
                editor.AddDerived(new DerivedColumn("Double", "Length", rows => rows.Select(r => N(1)).ToList(), description: "Computed in the window"));
                Assert.Equal("Computed in the window", editor.Tip(editor.Columns["Double"].Index, 0));
            });
        }

        [Fact]
        public void The_window_s_theme_decides_the_contrast_colours()
        {
            // One signal source (design-shell 4.5; the owner's answer on #147, 2026-12-19): the window's theme, not the editor.
            Assert.True(TableEditorColours.For(WindowTheme.Contrast()).IsContrast);
            TableEditorColours clay = TableEditorColours.For(WindowTheme.From(PackRegistry.ClayDark));
            Assert.False(clay.IsContrast);
            Assert.Equal(TableEditorColours.From(PackRegistry.ClayDark).Background, clay.Background);
            Assert.Equal("clay.dark", clay.Name);
            Assert.Throws<ArgumentNullException>(() => TableEditorColours.For(null));
        }

        [Fact]
        public void A_contrast_theme_takes_Windows_own_colours()
        {
            With(Piles, editor =>
            {
                Assert.Equal(SystemColors.Window, editor.BackgroundColor);
                Assert.Equal(SystemColors.WindowText, editor.GridColor);
                Assert.Equal(SystemColors.WindowText, editor.DefaultCellStyle.ForeColor);
                Assert.Equal(SystemColors.Control, editor.ColumnHeadersDefaultCellStyle.BackColor);
                Assert.False(editor.EnableHeadersVisualStyles);
            }, contrast: true);
        }

        private sealed class FakeThemeApi : IControlThemeApi
        {
            public readonly List<KeyValuePair<IntPtr, bool>> Calls = new List<KeyValuePair<IntPtr, bool>>();

            public readonly List<KeyValuePair<IntPtr, bool>> FieldCalls = new List<KeyValuePair<IntPtr, bool>>();

            public void SetDarkParts(IntPtr hwnd, bool dark) => Calls.Add(new KeyValuePair<IntPtr, bool>(hwnd, dark));

            public void SetDarkField(IntPtr hwnd, bool dark) => FieldCalls.Add(new KeyValuePair<IntPtr, bool>(hwnd, dark));
        }

        private static TableEditorColours ColoursFor(bool darkPack, bool contrast) => contrast
            ? TableEditorColours.Contrast()
            : TableEditorColours.From(darkPack ? PackRegistry.ClayDark : PackRegistry.ClayLight);

        [Theory]
        [InlineData(false, false, false)]
        [InlineData(true, false, true)]
        [InlineData(true, true, false)]
        public void The_choice_cell_s_editor_takes_the_dark_field_look_in_a_dark_pack_only(bool darkPack, bool contrast, bool dark)
        {
            // #974: Windows draws the choice cell's combo box in its light face unless asked for the dark one (DarkMode_CFD).
            Sta.Run(() =>
            {
                var api = new FakeThemeApi();
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 400) })
                using (var editor = new TestEditor(Piles, ColoursFor(darkPack, contrast)) { ThemeApi = api, Dock = DockStyle.Fill })
                {
                    form.Controls.Add(editor);
                    IntPtr unused = form.Handle;
                    editor.Bind(PilesRead());
                    editor.CurrentCell = editor.Rows[0].Cells["Type"];
                    Assert.True(editor.BeginEdit(false));
                    var combo = Assert.IsAssignableFrom<ComboBox>(editor.EditingControl);
                    Assert.True(combo.IsHandleCreated);
                    Assert.Equal(new KeyValuePair<IntPtr, bool>(combo.Handle, dark), api.FieldCalls.Last());
                    Assert.All(api.FieldCalls, c => Assert.Equal(dark, c.Value));
                    editor.CancelEdit();
                    editor.EndEdit();
                    Assert.Empty(editor.DataErrors);
                }
            });
        }

        [Fact]
        public void The_open_choice_editor_follows_a_theme_change_and_a_text_editor_is_never_asked()
        {
            Sta.Run(() =>
            {
                var api = new FakeThemeApi();
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 400) })
                using (var editor = new TestEditor(Piles, ColoursFor(false, false)) { ThemeApi = api, Dock = DockStyle.Fill })
                {
                    form.Controls.Add(editor);
                    IntPtr unused = form.Handle;
                    editor.Bind(PilesRead());

                    editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                    Assert.True(editor.BeginEdit(false));
                    Assert.IsAssignableFrom<TextBox>(editor.EditingControl);
                    Assert.Empty(api.FieldCalls);
                    editor.CancelEdit();
                    editor.EndEdit();

                    editor.CurrentCell = editor.Rows[0].Cells["Type"];
                    Assert.True(editor.BeginEdit(false));
                    IntPtr combo = editor.EditingControl.Handle;
                    api.FieldCalls.Clear();
                    editor.Colours = ColoursFor(true, false);
                    Assert.Equal(new KeyValuePair<IntPtr, bool>(combo, true), api.FieldCalls.Single());
                    editor.Colours = TableEditorColours.Contrast();
                    Assert.Equal(new KeyValuePair<IntPtr, bool>(combo, false), api.FieldCalls.Last());
                    editor.CancelEdit();
                    editor.EndEdit();

                    // The editor Windows reuses is asked again each time it opens, in the theme of the moment.
                    editor.Colours = ColoursFor(true, false);
                    api.FieldCalls.Clear();
                    editor.CurrentCell = editor.Rows[1].Cells["Type"];
                    Assert.True(editor.BeginEdit(false));
                    Assert.Equal(new KeyValuePair<IntPtr, bool>(editor.EditingControl.Handle, true), api.FieldCalls.Last());

                    // A handle Windows makes anew, as a property such as RightToLeft does, has lost its theme: it is asked again.
                    Control open = editor.EditingControl;
                    IntPtr first = open.Handle;
                    open.RightToLeft = RightToLeft.Yes;
                    Assert.NotEqual(first, open.Handle);
                    Assert.Equal(new KeyValuePair<IntPtr, bool>(open.Handle, true), api.FieldCalls.Last());
                    editor.CancelEdit();
                    editor.EndEdit();
                    Assert.Empty(editor.DataErrors);
                }
            });
        }

        [Theory]
        [InlineData(false, false, false)]
        [InlineData(true, false, true)]
        [InlineData(true, true, false)]
        public void Windows_own_parts_go_dark_through_the_host_s_seam_in_a_dark_pack_only(bool darkPack, bool contrast, bool dark)
        {
            var api = new FakeThemeApi();
            using (var form = new Form { ShowInTaskbar = false })
            using (var editor = new TestEditor(Piles, TableEditorColours.From(PackRegistry.ClayLight)) { ThemeApi = api })
            {
                form.Controls.Add(editor);
                IntPtr unused = form.Handle;
                api.Calls.Clear();
                editor.Colours = contrast
                    ? TableEditorColours.Contrast()
                    : TableEditorColours.From(darkPack ? PackRegistry.ClayDark : PackRegistry.ClayLight);
                Assert.Contains(new KeyValuePair<IntPtr, bool>(editor.Handle, dark), api.Calls);
                Assert.All(api.Calls, c => Assert.Equal(dark, c.Value));
            }
        }

        [Fact]
        public void Rows_are_34_logical_pixels_high_at_the_window_s_DPI()
        {
            // The window passes its DPI in (design-shell 4.3); until then the grid is drawn at 96.
            With(Piles, editor =>
            {
                editor.Bind(PilesRead());
                Assert.Equal(34, editor.Rows[0].Height);
                editor.ApplyDpi(144);
                Assert.Equal(51, editor.Rows[0].Height);
                Assert.Equal(51, editor.RowTemplate.Height);
                editor.ApplyDpi(192);
                Assert.Equal(DpiScale.ToPixels(TableEditor.RowHeight, 192), editor.Rows[0].Height);
                Assert.Equal(68, editor.Rows[0].Height);
                editor.ApplyDpi(0);
                Assert.Equal(34, editor.Rows[0].Height);
            });
        }

        [Fact]
        public void The_text_follows_the_window_s_DPI_by_pixel_size()
        {
            // #1698: the window's own font, 13 px, and its headers semibold at 12 px, as v26's; design-shell 4.3 rule 4: in
            // pixels at the window's DPI, never the font WinForms gives a control.
            With(Piles, editor =>
            {
                void Text(float body, float header)
                {
                    Font head = editor.ColumnHeadersDefaultCellStyle.Font;
                    Assert.Equal(("Segoe UI", body, GraphicsUnit.Pixel), (editor.Font.Name, editor.Font.Size, editor.Font.Unit));
                    Assert.Equal(("Segoe UI Semibold", header, GraphicsUnit.Pixel), (head.Name, head.Size, head.Unit));
                    Assert.Same(head, editor.Columns["Length"].HeaderCell.InheritedStyle.Font);
                }
                Text(13, 12);
                editor.ApplyDpi(192);
                Font at192 = editor.Font;
                Text(26, 24);
                editor.ApplyDpi(96);
                Text(13, 12);
                Assert.NotSame(at192, editor.Font);
            });
        }

        [Fact]
        public void Values_and_their_headers_stand_off_the_columns_edges_and_a_contrast_theme_keeps_windows_own()
        {
            // #1698: v26's 8 px, 5 beside the 3 Windows leaves by a text. With no line between columns, a number and the words
            // of the next column would nearly touch without it.
            With(Piles, editor =>
            {
                editor.AllowUserToAddRows = true;
                void Sides(int side)
                {
                    var wanted = new Padding(side, 0, side, 0);
                    Assert.Equal(wanted, editor.Rows[0].Cells["Length"].InheritedStyle.Padding);
                    Assert.Equal(wanted, editor.Columns["Length"].HeaderCell.InheritedStyle.Padding);
                }
                Sides(5);
                editor.ApplyDpi(192);
                Sides(10);
                editor.Colours = TableEditorColours.Contrast();
                Sides(0);
                editor.Colours = TableEditorColours.From(PackRegistry.ClayDark);
                Sides(10);
            });
        }

        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        public void A_press_anywhere_on_the_drawn_delete_button_is_on_its_content(int dpi)
        {
            // #1705's gate: Windows asks for the delete only on the cell's content, which the values' padding narrowed, while
            // the lit button is drawn from the whole cell. A press near its side lit it and did nothing.
            With(Piles, editor =>
            {
                editor.ApplyDpi(dpi);
                editor.Bind(PilesRead());
                Rectangle content = editor.Rows[0].Cells[editor.DeleteColumn.Index].ContentBounds;
                Assert.InRange(content.Left, 0, DpiScale.ToPixels(1, dpi));
                Assert.InRange(content.Right, editor.DeleteColumn.Width - DpiScale.ToPixels(3, dpi), editor.DeleteColumn.Width);
            });
        }

        [Fact]
        public void The_same_DPI_twice_leaves_the_grid_and_its_menu_a_font_they_can_draw_with()
        {
            // #1366: WinForms' Control.Font keeps a font equal to the one it holds, so a second pass at the DPI the grid already
            // had disposed the font the grid and its row menu still held, and a grid drawn after it would paint a red X.
            With(Piles, editor =>
            {
                editor.ApplyDpi(96);
                editor.ApplyDpi(96);
                Assert.True(DeleteFontHandle(editor.Font.ToHfont()));
                Assert.True(DeleteFontHandle(editor.RowMenu.Font.ToHfont()));

                editor.ApplyDpi(144);
                Assert.True(DeleteFontHandle(editor.Font.ToHfont()));
                Assert.Equal(GraphicsUnit.Pixel, editor.Font.Unit);
            });
        }

        [System.Runtime.InteropServices.DllImport("gdi32.dll", EntryPoint = "DeleteObject")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool DeleteFontHandle(IntPtr handle);
    }
}
