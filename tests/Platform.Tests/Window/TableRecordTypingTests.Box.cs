using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// A TRUE or FALSE value in a table's record (#1556, RebarX's «check box بجانب الكود», -7964274316): Windows' own check
    /// box, ticked or cleared as the table holds the value, which Space or a click changes as one Set. The view is never
    /// shown, as in the typing tests above.
    /// </summary>
    public partial class TableRecordTypingTests
    {
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_CHAR = 0x0102;

        private static readonly TableSchema Rounding = new TableSchema("rounding", "Rounding", new string[0], new[]
        {
            new ColumnSpec("Stock length", ColumnType.Number, true, unit: "mm"),
            new ColumnSpec("Round", ColumnType.Boolean, false),
        }, new TableSheetLayout("Rounding"));

        private static readonly RecordSection[] BoxSections =
        {
            new RecordSection("Code", null, new[]
            {
                RecordRow.Column("Stock length", null),
                RecordRow.Column("Round", "As the code says"),
            }),
        };

        // The section's rows: Stock length, Round.
        private const int Round = 1;

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_TRUE_or_FALSE_value_is_a_check_box_ticked_as_the_cell_holds_it(bool held)
        {
            WithBox(CellValue.FromBoolean(held), (store, edits, view) =>
            {
                DataGridViewCell box = Box(view);
                Assert.IsAssignableFrom<DataGridViewCheckBoxCell>(box);
                Assert.Equal(held, box.Value);
                // The other values stay text.
                Assert.IsType<TableRecord.RecordValueCell>(view.Record.Grids[0].Rows[0].Cells[TableRecord.ValueName]);
            });
        }

        [Fact]
        public void Space_clears_and_ticks_the_box_each_press_one_Set_that_the_store_holds()
        {
            WithBox(CellValue.FromBoolean(true), (store, edits, view) =>
            {
                Press(view);
                Assert.Equal(1, store.Calls);
                Assert.Equal(CellValue.FromBoolean(false), store.Read(Rounding).Snapshot.Rows[0]["Round"]);
                Assert.Equal(false, Box(view).Value);
                Assert.Equal(false, Box(view).EditedFormattedValue);

                Press(view);
                Assert.Equal(2, store.Calls);
                Assert.Equal(CellValue.FromBoolean(true), store.Read(Rounding).Snapshot.Rows[0]["Round"]);
                Assert.Equal(true, Box(view).Value);
            });
        }

        [Fact]
        public void A_read_while_the_box_is_current_shows_in_it()
        {
            WithBox(CellValue.FromBoolean(true), (store, edits, view) =>
            {
                Press(view);
                // Excel ticks it again by hand while the box is the current cell.
                DataGridView grid = view.Record.Grids[0];
                Assert.Same(Box(view), grid.CurrentCell);
                store.SetCell(Rounding.TableId, view.Editor.EditorRows[0].SheetRow, "Round", CellValue.FromBoolean(true));
                edits.Reload();
                view.Bind(edits.Current.Tables[Rounding.TableId]);
                Assert.Equal(true, Box(view).Value);
                Assert.Equal(true, Box(view).EditedFormattedValue);
                int calls = store.Calls;
                // The next press starts from what the table holds.
                Press(view);
                Assert.Equal(calls + 1, store.Calls);
                Assert.Equal(CellValue.FromBoolean(false), store.Read(Rounding).Snapshot.Rows[0]["Round"]);
            });
        }

        [Fact]
        public void A_box_on_a_table_that_cannot_be_changed_takes_no_press()
        {
            WithBox(CellValue.FromBoolean(true), (store, edits, view) =>
            {
                Assert.Empty(Drawn(view));
                Assert.True(((TableRecord.RecordBoxCell)Box(view)).Pressable);
                view.Editor.SetReadOnly("The workbook is read-only.");
                view.Bind(edits.Current.Tables[Rounding.TableId]);
                Assert.True(Box(view).ReadOnly);
                Assert.Empty(Drawn(view));
                Assert.False(((TableRecord.RecordBoxCell)Box(view)).Pressable);
                Press(view);
                Assert.Equal(0, store.Calls);
                Assert.Equal(true, Box(view).Value);
            });
        }

        [Fact]
        public void A_blank_box_shows_its_fallback_and_a_press_sends_the_other_value()
        {
            WithBox(CellValue.Empty, (store, edits, view) =>
            {
                Assert.Equal(true, Box(view).Value);
                Press(view);
                Assert.Equal(1, store.Calls);
                Assert.Equal(CellValue.FromBoolean(false), store.Read(Rounding).Snapshot.Rows[0]["Round"]);
            }, fallback: true);
        }

        [Fact]
        public void A_blank_with_no_fallback_draws_the_mixed_box_and_a_press_ticks_it()
        {
            WithBox(CellValue.Empty, (store, edits, view) =>
            {
                Assert.Null(Box(view).Value);
                Assert.True(((TableRecord.RecordBoxCell)Box(view)).Neither);
                Assert.Empty(Drawn(view));
                Press(view);
                Assert.Equal(1, store.Calls);
                Assert.Equal(CellValue.FromBoolean(true), store.Read(Rounding).Snapshot.Rows[0]["Round"]);
            });
        }

        [Fact]
        public void A_value_that_is_neither_draws_the_mixed_box_and_the_row_says_why()
        {
            WithBox(CellValue.FromText("Yes"), (store, edits, view) =>
            {
                DataGridViewRow row = view.Record.Grids[0].Rows[Round];
                Assert.Null(row.Cells[TableRecord.ValueName].Value);
                Assert.True(((TableRecord.RecordBoxCell)Box(view)).Neither);
                Assert.Contains("needs TRUE or FALSE", row.Cells[TableRecord.ValueName].ToolTipText);
                Assert.NotNull(row.Tag);
                Assert.Empty(Drawn(view));
            });
        }

        [Fact]
        public void With_no_row_the_box_draws_nothing_and_takes_no_press()
        {
            WithBox(CellValue.FromBoolean(true), (store, edits, view) =>
            {
                TableEditorRow row = view.Editor.EditorRows[0];
                store.DeleteRows(Rounding, new[] { new RowRef(row.Key, row.SheetRow) });
                int calls = store.Calls;
                edits.Reload();
                view.Bind(edits.Current.Tables[Rounding.TableId]);
                Assert.Null(Box(view).Value);
                Assert.False(((TableRecord.RecordBoxCell)Box(view)).Neither);
                Assert.True(Box(view).ReadOnly);
                Assert.Empty(Drawn(view));
                Press(view);
                Assert.Equal(calls, store.Calls);
            });
        }

        /// <summary>
        /// With no row the box's cell draws as an empty value cell does (the review of #1626): no box, ticked, cleared or
        /// mixed. A grid on a form never shown displays no cell, so the cell is measured from the columns and the rows.
        /// </summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void With_no_row_the_box_cell_draws_as_an_empty_value_cell(bool fromTrue)
        {
            WithBox(fromTrue ? CellValue.FromBoolean(true) : CellValue.FromText("Yes"), (store, edits, view) =>
            {
                TableEditorRow row = view.Editor.EditorRows[0];
                store.DeleteRows(Rounding, new[] { new RowRef(row.Key, row.SheetRow) });
                edits.Reload();
                view.Bind(edits.Current.Tables[Rounding.TableId]);
                DataGridView grid = view.Record.Grids[0];
                grid.Width = Math.Max(grid.Width, 400);
                using (var bitmap = new Bitmap(Math.Max(grid.Width, 1), Math.Max(grid.Height, 1)))
                {
                    grid.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                    Rectangle above = ValueCellBounds(grid, 0), box = ValueCellBounds(grid, Round);
                    Assert.True(above.Width > 8 && above.Height > 8 && box.Bottom <= bitmap.Height && box.Right <= bitmap.Width,
                                "no room to compare: " + above + " " + box + " in " + bitmap.Size);
                    Assert.Equal(PixelsIn(bitmap, above), PixelsIn(bitmap, box));
                }
            });
        }

        /// <summary>
        /// A TRUE or FALSE typed as text draws the mixed box (the review of #1626): the box decides by the value's kind, as the
        /// read does, never by the words it is drawn as, so the page shows what the read names as wrong. Every box sits in the
        /// middle of its cell, the mixed box too.
        /// </summary>
        [Theory]
        [InlineData("FALSE")]
        [InlineData("TRUE")]
        [InlineData("false")]
        public void A_TRUE_or_FALSE_typed_as_text_draws_the_mixed_box_in_the_middle_of_its_cell(string text)
        {
            WithBox(CellValue.FromText(text), (store, edits, view) =>
            {
                Assert.Null(Box(view).Value);
                Assert.True(((TableRecord.RecordBoxCell)Box(view)).Neither);
                Assert.Contains("needs TRUE or FALSE", Box(view).ToolTipText);
                Assert.Equal(DataGridViewContentAlignment.MiddleCenter, Box(view).Style.Alignment);
            });
        }

        /// <summary>
        /// A read shown in the box writes nothing back (the review of #1626): the record sets the box as it shows a read, which
        /// the grid reports as a change, and only a press is the user's. A value that is neither and a blank both show without
        /// a Set.
        /// </summary>
        [Theory]
        [InlineData(true, "Yes")]
        [InlineData(false, "")]
        public void A_read_shown_in_the_box_writes_nothing_back(bool start, string read)
        {
            WithBox(CellValue.FromBoolean(start), (store, edits, view) =>
            {
                CellValue value = read.Length == 0 ? CellValue.Empty : CellValue.FromText(read);
                store.SetCell(Rounding.TableId, view.Editor.EditorRows[0].SheetRow, "Round", value);
                int calls = store.Calls;
                edits.Reload();
                view.Bind(edits.Current.Tables[Rounding.TableId]);
                Assert.Equal(calls, store.Calls);
                Assert.Equal(value, store.Read(Rounding).Snapshot.Rows[0]["Round"]);
            }, fallback: true);
        }

        /// <summary>
        /// A screen reader hears the box as it is drawn (the review of #1626): mixed for a value that is neither, not cleared,
        /// and with no row neither ticked nor cleared but unavailable.
        /// </summary>
        [Fact]
        public void A_screen_reader_hears_the_mixed_box_as_mixed_and_a_box_with_no_row_as_unavailable()
        {
            const AccessibleStates told = AccessibleStates.Mixed | AccessibleStates.Checked | AccessibleStates.Unavailable;
            WithBox(CellValue.FromText("Yes"), (store, edits, view) =>
            {
                Assert.Equal(AccessibleStates.Mixed, Box(view).AccessibilityObject.State & told);
                Assert.Equal(string.Empty, Box(view).AccessibilityObject.Value);
            });
            WithBox(CellValue.FromBoolean(false), (store, edits, view) =>
            {
                Assert.Equal(AccessibleStates.None, Box(view).AccessibilityObject.State & told);
                Assert.Equal("False", Box(view).AccessibilityObject.Value);
            });
            WithBox(CellValue.FromBoolean(true), (store, edits, view) =>
            {
                TableEditorRow row = view.Editor.EditorRows[0];
                store.DeleteRows(Rounding, new[] { new RowRef(row.Key, row.SheetRow) });
                edits.Reload();
                view.Bind(edits.Current.Tables[Rounding.TableId]);
                Assert.Equal(AccessibleStates.Unavailable, Box(view).AccessibilityObject.State & told);
                Assert.Equal(string.Empty, Box(view).AccessibilityObject.Value);
            });
        }

        /// <summary>
        /// A screen reader names the box as its row's label (#1556's design review, 2): the grid's own name, "Value Row n",
        /// says neither what the box sets nor why.
        /// </summary>
        [Fact]
        public void A_screen_reader_names_the_box_as_its_rows_label()
        {
            WithBox(CellValue.FromBoolean(true), (store, edits, view) =>
            {
                Assert.Equal("Round", Box(view).AccessibilityObject.Name);
                Assert.Equal("True", Box(view).AccessibilityObject.Value);
            });
        }

        /// <summary>
        /// The keyboard's walk on the box (#1556's design review, 8): F2, a letter, Enter and Tab set nothing; the arrows
        /// leave the box and come back to it; Space ticks it each time, and the box stays current after each press. Shift+Tab
        /// is Tab's walk back: a sent key carries no Shift.
        /// </summary>
        [Fact]
        public void Only_Space_sets_the_box_and_the_box_stays_current_after_each_press()
        {
            WithBox(CellValue.FromBoolean(true), (store, edits, view) =>
            {
                DataGridView grid = view.Record.Grids[0];
                grid.Focus();
                grid.CurrentCell = Box(view);
                Application.DoEvents();
                Key(grid, Keys.F2);
                Key(grid, Keys.T, 't');
                Assert.Equal(0, store.Calls);
                Key(grid, Keys.Up);
                Assert.Equal(Round - 1, grid.CurrentCell.RowIndex);
                Key(grid, Keys.Down);
                Assert.Same(Box(view), grid.CurrentCell);
                Key(grid, Keys.Space);
                Assert.Equal(1, store.Calls);
                Assert.Equal(false, Box(view).Value);
                Assert.Same(Box(view), grid.CurrentCell);
                Key(grid, Keys.Enter);
                Assert.Equal(1, store.Calls);
                Assert.Same(Box(view), grid.CurrentCell);
                Key(grid, Keys.Space);
                Assert.Equal(2, store.Calls);
                Assert.Equal(true, Box(view).Value);
                Assert.Equal(CellValue.FromBoolean(true), store.Read(Rounding).Snapshot.Rows[0]["Round"]);
                Key(grid, Keys.Tab);
                Assert.Equal(2, store.Calls);
            });
        }

        /// <summary>
        /// The box's own drawing, in a bare grid so nothing else differs (#1556's design review, 5 and 6): Windows' mixed box
        /// for a value that is neither TRUE nor FALSE, not a cleared one; Windows' disabled box where the table takes no
        /// press, not a live one.
        /// </summary>
        [Fact]
        public void The_box_draws_the_mixed_box_for_neither_and_the_disabled_box_where_no_press_is_taken()
        {
            string cleared = Lone(false, neither: false, readOnly: false);
            string mixed = Lone(null, neither: true, readOnly: false);
            string ticked = Lone(true, neither: false, readOnly: false);
            Assert.NotEqual(cleared, mixed);
            Assert.NotEqual(ticked, mixed);
            Assert.NotEqual(ticked, Lone(true, neither: false, readOnly: true));
            Assert.NotEqual(cleared, Lone(false, neither: false, readOnly: true));
            Assert.NotEqual(mixed, Lone(null, neither: true, readOnly: true));

            // Each disabled box draws its own state (the review of #1626): a read-only TRUE is no cleared box, nor is a
            // read-only value that is neither.
            string clearedDisabled = Lone(false, neither: false, readOnly: true);
            Assert.NotEqual(Lone(true, neither: false, readOnly: true), clearedDisabled);
            Assert.NotEqual(Lone(null, neither: true, readOnly: true), clearedDisabled);
        }



        // ---------------------------------------------------------------------------------------------------------------

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

        private static DataGridViewCell Box(TableView view) => view.Record.Grids[0].Rows[Round].Cells[TableRecord.ValueName];

        // The value cell of a record's row, from the columns' widths and the rows' heights.
        private static Rectangle ValueCellBounds(DataGridView grid, int row)
        {
            DataGridViewColumn value = grid.Columns[TableRecord.ValueName];
            int x = grid.RowHeadersVisible ? grid.RowHeadersWidth : 0;
            foreach (DataGridViewColumn c in grid.Columns)
                if (c.Visible && c.DisplayIndex < value.DisplayIndex) x += c.Width;
            int y = grid.ColumnHeadersVisible ? grid.ColumnHeadersHeight : 0;
            for (int i = 0; i < row; i++) y += grid.Rows[i].Height;
            return new Rectangle(x, y, value.Width, grid.Rows[row].Height);
        }

        // The pixels inside a cell's borders, which the rows share.
        private static string PixelsIn(Bitmap bitmap, Rectangle cell)
        {
            var pixels = new List<int>();
            for (int y = cell.Top + 4; y < cell.Bottom - 4; y++)
                for (int x = cell.Left + 4; x < cell.Right - 4; x++)
                    pixels.Add(bitmap.GetPixel(x, y).ToArgb());
            return cell.Width + "x" + cell.Height + ":" + string.Join(",", pixels);
        }

        // Space on the box, down and up, as the keyboard sends it; then the posts run, as the read that follows a Set does.
        private static void Press(TableView view)
        {
            DataGridView grid = view.Record.Grids[0];
            grid.Focus();
            grid.CurrentCell = Box(view);
            SendMessage(grid.Handle, WM_KEYDOWN, (IntPtr)(int)Keys.Space, (IntPtr)1);
            SendMessage(grid.Handle, WM_KEYUP, (IntPtr)(int)Keys.Space, new IntPtr(unchecked((int)0xC0000001)));
            Application.DoEvents();
        }

        /// <summary>
        /// Draws the record's section and returns the grid's DataErrors and the box's formatted value if it was asked for one
        /// that is no bool: none, when the record shows a box with no value as it should.
        /// </summary>
        private static void Key(DataGridView grid, Keys key, char typed = '\0')
        {
            SendMessage(grid.Handle, WM_KEYDOWN, (IntPtr)(int)key, (IntPtr)1);
            if (typed != '\0') SendMessage(grid.Handle, WM_CHAR, (IntPtr)typed, (IntPtr)1);
            SendMessage(grid.Handle, WM_KEYUP, (IntPtr)(int)key, new IntPtr(unchecked((int)0xC0000001)));
            Application.DoEvents();
        }

        /// <summary>A grid of one box, drawn: its pixels, to tell one drawn state from another.</summary>
        private static string Lone(object value, bool neither, bool readOnly)
        {
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(300, 200) })
            using (var grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, RowHeadersVisible = false })
            {
                form.Controls.Add(grid);
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = TableRecord.ValueName });
                grid.Rows.Add();
                var box = new TableRecord.RecordBoxCell { Neither = neither, Pressable = !readOnly };
                grid.Rows[0].Cells[0] = box;
                box.Value = value;
                box.ReadOnly = readOnly;
                IntPtr made = form.Handle;
                IntPtr own = grid.Handle;
                grid.CurrentCell = null;
                using (var bitmap = new Bitmap(grid.Width, grid.Height))
                {
                    grid.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                    var pixels = new List<int>();
                    for (int y = 0; y < bitmap.Height; y++)
                        for (int x = 0; x < bitmap.Width; x++)
                            pixels.Add(bitmap.GetPixel(x, y).ToArgb());
                    return string.Join(",", pixels);
                }
            }
        }

        private static List<string> Drawn(TableView view)
        {
            DataGridView grid = view.Record.Grids[0];
            var errors = new List<string>();
            DataGridViewDataErrorEventHandler said = (s, e) => errors.Add(e.Exception.Message);
            grid.DataError += said;
            try
            {
                grid.Width = Math.Max(grid.Width, 400);
                using (var bitmap = new Bitmap(Math.Max(grid.Width, 1), Math.Max(grid.Height, 1)))
                    grid.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                if (!(Box(view).FormattedValue is bool)) errors.Add("formatted as " + Box(view).FormattedValue);
            }
            finally
            {
                grid.DataError -= said;
            }
            return errors;
        }

        /// <summary>
        /// One Rounding row (Stock length 12000, Round as <paramref name="round"/>) in an in-memory store, shown as its record
        /// as <see cref="With"/> shows Settings'. <paramref name="fallback"/> gives a blank Round the fallback TRUE.
        /// </summary>
        private static void WithBox(CellValue round, Action<InMemoryTableStore, EditService, TableView> act, bool fallback = false)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Rounding.TableId, Rounding.DefaultName, TableSheetLayout.HeaderRow, Rounding.Columns.Select(c => c.Header).ToArray(),
                      new[] { new[] { CellValue.FromNumber(12000), round } });
            var edits = new EditService(new[] { Rounding }, store, TextHasher.Instance);
            edits.Reload();
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi(), new FakeControlThemeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                TableView table = view.CreateTable(Rounding);
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 600) })
                {
                    table.Dock = DockStyle.Fill;
                    form.Controls.Add(table);
                    if (fallback) table.SetFallback(new BlankFallback("Round", r => CellValue.FromBoolean(true), "As creation writes it"));
                    table.ShowAsRecord(BoxSections);
                    IntPtr made = form.Handle;
                    IntPtr own = table.Handle;
                    IntPtr record = table.Record.Handle;
                    foreach (DataGridView grid in table.Record.Grids) { IntPtr g = grid.Handle; }
                    table.Bind(edits.Current.Tables[Rounding.TableId]);
                    // The posts the handles made run, as they do long before a user presses anything: the record clears
                    // the cell Windows makes current (TableRecord.Unselect).
                    Application.DoEvents();
                    using (TableEdits.Attach(table, edits, Rounding.TableId))
                    {
                        act(store, edits, table);
                    }
                }
            }
        }
    }
}
