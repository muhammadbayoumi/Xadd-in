using System;
using System.Drawing;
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
    /// A value typed into a table's record (#1319, the owner's «Settings editable», #1277 -7902987302): it leaves through the
    /// grid's commit as one Set, as a typed cell does. The view is never shown: handles are made, nothing is drawn on screen,
    /// and the store is in memory, as in <see cref="TableViewAddTests"/>.
    /// </summary>
    public class TableRecordTypingTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);

        private static readonly TableSchema Settings = new TableSchema("settings", "Settings", new string[0], new[]
        {
            new ColumnSpec("Stock length", ColumnType.Number, true, unit: "mm"),
            new ColumnSpec("Cover", ColumnType.Number, false, unit: "mm"),
            new ColumnSpec("Ring distribution", ColumnType.Choice, false, choices: new[] { "Even", "Ends first", "Middle first" }),
        }, new TableSheetLayout("Settings"));

        private static readonly RecordSection[] Sections =
        {
            new RecordSection("From the code", null, new[]
            {
                RecordRow.Fixed("Minimum lap", "300", "mm", "ACI 318-19"),
                RecordRow.Column("Ring distribution", null),
            }),
            new RecordSection("Bars", null, new[]
            {
                RecordRow.Column("Stock length", "the supplier"),
                RecordRow.Column("Cover", null),
            }),
        };

        // Section 1's rows: Stock length, Cover.
        private const int Bars = 1;
        private const int Stock = 0;
        private const int Cover = 1;

        [Fact]
        public void Typing_a_value_and_leaving_the_cell_sends_one_Set_that_the_store_holds()
        {
            With((store, edits, view) =>
            {
                Assert.True(Type(view, Bars, Cover, "75"));

                Assert.Equal(1, store.Calls);
                Assert.Equal(CellValue.FromNumber(75), store.Read(Settings).Snapshot.Rows[0]["Cover"]);
                // The read that follows shows it, in the grid's format.
                Application.DoEvents();
                Assert.Equal(Shown(view, "Cover"), Value(view, Bars, Cover));
                Assert.Equal(CellValue.FromNumber(75), view.Editor.EditorRows[0]["Cover"]);
            });
        }

        [Fact]
        public void A_value_typed_back_sends_nothing()
        {
            With((store, edits, view) =>
            {
                Assert.True(Type(view, Bars, Stock, "12000"));
                Assert.Equal(0, store.Calls);
            });
        }

        [Fact]
        public void A_value_the_check_refuses_keeps_the_editor_open_says_why_and_sends_nothing()
        {
            With((store, edits, view) =>
            {
                // A required number left blank: the platform's check refuses it, as the table's cell would, and moving on
                // (Enter, Tab, an arrow) is held.
                DataGridView grid = view.Record.Grids[Bars];
                Open(grid, Stock, "");
                Assert.False(MoveTo(grid, Cover));
                Assert.True(grid.IsCurrentCellInEditMode);
                Assert.False(string.IsNullOrEmpty(grid.Rows[Stock].Cells[TableRecord.ValueName].ToolTipText));
                Assert.NotNull(grid.Rows[Stock].Tag);
                Assert.Equal(0, store.Calls);

                // Escape takes the value and the words back.
                grid.CancelEdit();
                Assert.True(grid.EndEdit());
                Assert.Null(grid.Rows[Stock].Tag);
                Assert.Equal(Shown(view, "Stock length"), Value(view, Bars, Stock));
                Assert.Equal(0, store.Calls);
            });
        }

        [Fact]
        public void Only_a_value_takes_typing_labels_units_sources_and_fixed_rows_stay_read_only()
        {
            With((store, edits, view) =>
            {
                DataGridView code = view.Record.Grids[0];
                // The fixed row's value is the record's own, never typed into.
                Assert.True(code.Rows[0].Cells[TableRecord.ValueName].ReadOnly);
                Assert.False(code.Rows[1].Cells[TableRecord.ValueName].ReadOnly);
                foreach (DataGridView grid in view.Record.Grids)
                    foreach (string name in new[] { TableRecord.ColumnName, TableRecord.UnitName, TableRecord.SourceName })
                        Assert.All(grid.Rows.Cast<DataGridViewRow>(), r => Assert.True(r.Cells[name].ReadOnly));
                Assert.False(Type(view, 0, 0, "400"));
                Assert.Equal(0, store.Calls);
            });
        }

        [Fact]
        public void A_choice_typed_in_its_own_words_is_sent()
        {
            With((store, edits, view) =>
            {
                Assert.True(Type(view, 0, 1, "Middle first"));
                Assert.Equal(1, store.Calls);
                Assert.Equal(CellValue.FromText("Middle first"), store.Read(Settings).Snapshot.Rows[0]["Ring distribution"]);
            });
        }

        [Fact]
        public void A_table_that_cannot_be_changed_takes_no_typing()
        {
            With((store, edits, view) =>
            {
                view.Editor.SetReadOnly("The workbook is read-only.");
                view.Bind(edits.Current.Tables[Settings.TableId]);
                Assert.True(view.Record.Grids[Bars].Rows[Cover].Cells[TableRecord.ValueName].ReadOnly);
                Assert.False(Type(view, Bars, Cover, "75"));
                Assert.Equal(0, store.Calls);
            });
        }

        [Fact]
        public void A_refused_value_closed_without_validating_never_leaves_and_the_row_says_why()
        {
            With((store, edits, view) =>
            {
                DataGridView grid = view.Record.Grids[Bars];
                Open(grid, Stock, "");
                // As when the window closes the editor itself: EndEdit does not validate.
                Assert.True(grid.EndEdit());
                Assert.Equal(0, store.Calls);
                Assert.Equal(Shown(view, "Stock length"), Value(view, Bars, Stock));
                Assert.NotNull(grid.Rows[Stock].Tag);
                Assert.False(string.IsNullOrEmpty(grid.Rows[Stock].Cells[TableRecord.ValueName].ToolTipText));
            });
        }

        // ---------------------------------------------------------------------------------------------------------------

        private static void Open(DataGridView grid, int row, string text)
        {
            grid.Focus();
            grid.CurrentCell = grid.Rows[row].Cells[TableRecord.ValueName];
            Assert.True(grid.BeginEdit(true));
            grid.EditingControl.Text = text;
            grid.NotifyCurrentCellDirty(true);
        }

        // Moves to another value, as Enter or an arrow does: false when the grid held the cell.
        private static bool MoveTo(DataGridView grid, int row)
        {
            try
            {
                grid.CurrentCell = grid.Rows[row].Cells[TableRecord.ValueName];
            }
            catch (InvalidOperationException)
            {
                return false;
            }
            return grid.CurrentCell.RowIndex == row;
        }

        /// <summary>
        /// Types into a record value and commits it, as Enter does: false when the editor did not open, or the value was
        /// refused and the editor stays open.
        /// </summary>
        private static bool Type(TableView view, int section, int row, string text)
        {
            DataGridView grid = view.Record.Grids[section];
            grid.Focus();
            grid.CurrentCell = grid.Rows[row].Cells[TableRecord.ValueName];
            if (!grid.BeginEdit(true)) return false;
            grid.EditingControl.Text = text;
            grid.NotifyCurrentCellDirty(true);
            return grid.EndEdit();
        }

        private static string Value(TableView view, int section, int row) =>
            view.Record.Grids[section].Rows[row].Cells[TableRecord.ValueName].Value as string;

        // What the table's grid shows for its first row's column.
        private static string Shown(TableView view, string header)
        {
            int column = view.Editor.Columns[header].Index;
            return view.Editor.FormatCell(column, 0, view.Editor.Rows[0].Cells[column].Value, new DataGridViewCellStyle()).Value as string;
        }

        /// <summary>
        /// One Settings row in an in-memory store, read by a service, shown as its record in a window table that is never
        /// shown, attached to the service. The handles are made, so a post runs at the next DoEvents.
        /// </summary>
        private static void With(Action<InMemoryTableStore, EditService, TableView> act)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Settings.TableId, Settings.DefaultName, TableSheetLayout.HeaderRow, Settings.Columns.Select(c => c.Header).ToArray(),
                      new[] { new[] { CellValue.FromNumber(12000), CellValue.FromNumber(50), CellValue.FromText("Even") } });
            var edits = new EditService(new[] { Settings }, store, TextHasher.Instance);
            edits.Reload();
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi(), new FakeControlThemeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                TableView table = view.CreateTable(Settings);
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 600) })
                {
                    table.Dock = DockStyle.Fill;
                    form.Controls.Add(table);
                    table.ShowAsRecord(Sections);
                    IntPtr made = form.Handle;
                    IntPtr own = table.Handle;
                    IntPtr record = table.Record.Handle;
                    foreach (DataGridView grid in table.Record.Grids) { IntPtr g = grid.Handle; }
                    table.Bind(edits.Current.Tables[Settings.TableId]);
                    using (TableEdits.Attach(table, edits, Settings.TableId))
                    {
                        act(store, edits, table);
                    }
                }
            }
        }

        private sealed class FakeControlThemeApi : IControlThemeApi
        {
            public void SetDarkParts(IntPtr hwnd, bool dark)
            {
            }

            public void SetDarkField(IntPtr hwnd, bool dark)
            {
            }
        }

        // A real hidden owner, never shown, as TableEditsTests' window.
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
