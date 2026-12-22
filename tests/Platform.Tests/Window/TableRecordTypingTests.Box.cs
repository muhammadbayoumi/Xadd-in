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
                view.Editor.SetReadOnly("The workbook is read-only.");
                view.Bind(edits.Current.Tables[Rounding.TableId]);
                Assert.True(Box(view).ReadOnly);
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
        public void A_blank_with_no_fallback_draws_no_box_and_a_press_ticks_it()
        {
            WithBox(CellValue.Empty, (store, edits, view) =>
            {
                Assert.Null(Box(view).Value);
                Assert.Empty(Drawn(view));
                Press(view);
                Assert.Equal(1, store.Calls);
                Assert.Equal(CellValue.FromBoolean(true), store.Read(Rounding).Snapshot.Rows[0]["Round"]);
            });
        }

        [Fact]
        public void A_value_that_is_neither_draws_no_box_and_the_row_says_why()
        {
            WithBox(CellValue.FromText("Yes"), (store, edits, view) =>
            {
                DataGridViewRow row = view.Record.Grids[0].Rows[Round];
                Assert.Null(row.Cells[TableRecord.ValueName].Value);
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
                Assert.True(Box(view).ReadOnly);
                Assert.Empty(Drawn(view));
                Press(view);
                Assert.Equal(calls, store.Calls);
            });
        }



        // ---------------------------------------------------------------------------------------------------------------

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

        private static DataGridViewCell Box(TableView view) => view.Record.Grids[0].Rows[Round].Cells[TableRecord.ValueName];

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
