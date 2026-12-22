using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform;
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
    /// <see cref="TableView.GoTo"/> (#1438, agreed with #1377's session on #1438 -7955662418): a finding's row puts the
    /// cursor on the cell its subject names, or says why it cannot. The cell is a typed column's, as that agreement asks.
    /// </summary>
    public class TableViewGoToTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);

        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        private static TableSnapshot ThreePiles() => PilesOf("A-01", "A-02", "A-03");

        // Piles with these keys, in order, 12, 14, 16 ... long; a null key leaves its cell blank.
        private static TableSnapshot PilesOf(params string[] keys)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, Piles.Columns.Select(c => c.Header).ToArray(),
                keys.Select((key, i) => new[] { key == null ? CellValue.Empty : CellValue.FromText(key), CellValue.FromNumber(12 + 2 * i) }).ToArray());
            return store.Read(Piles).Snapshot;
        }

        // A table over a window whose handle is made, never shown, put in a form as a page's body puts it, with the samples.
        private static void With(Action<TableView> act, TableSnapshot rows = null)
        {
            var api = new FakeControlThemeApi();
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi(), api))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                TableView table = view.CreateTable(Piles);
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(800, 400) })
                {
                    table.Dock = DockStyle.Fill;
                    form.Controls.Add(table);
                    IntPtr made = form.Handle;
                    table.PerformLayout();
                    table.Bind(rows ?? ThreePiles());
                    act(table);
                }
            }
        }

        private static string PileAt(DataGridViewCell cell) => cell.OwningRow.Cells["Pile"].FormattedValue as string;

        [Fact]
        public void A_cell_puts_the_cursor_on_its_row_in_its_typed_column()
        {
            With(table =>
            {
                Assert.Equal(TableGoTo.Shown, table.GoTo(TableEntities.Cell("piles", "A-02", "Length")));
                DataGridViewCell at = table.Editor.CurrentCell;
                Assert.Equal("Length", at.OwningColumn.Name);
                Assert.Equal("A-02", PileAt(at));
            });
        }

        [Fact]
        public void A_row_or_a_column_the_grid_does_not_show_puts_the_cursor_on_the_row_s_first_shown_cell()
        {
            With(table =>
            {
                DataGridViewColumn first = table.Editor.Columns.GetFirstColumn(DataGridViewElementStates.Visible);
                Assert.Equal(TableGoTo.Shown, table.GoTo(TableEntities.Row("piles", "A-03")));
                Assert.Equal(first.Index, table.Editor.CurrentCell.ColumnIndex);
                Assert.Equal("A-03", PileAt(table.Editor.CurrentCell));

                Assert.Equal(TableGoTo.Shown, table.GoTo(TableEntities.Cell("piles", "A-01", "No such column")));
                Assert.Equal(first.Index, table.Editor.CurrentCell.ColumnIndex);
                Assert.Equal("A-01", PileAt(table.Editor.CurrentCell));
            });
        }

        [Fact]
        public void Where_the_cursor_cannot_go_nothing_moves_and_the_result_says_why()
        {
            With(table =>
            {
                Assert.Equal(TableGoTo.Shown, table.GoTo(TableEntities.Cell("piles", "A-01", "Length")));
                DataGridViewCell before = table.Editor.CurrentCell;

                // Another table's subject, and a key the table no longer holds.
                Assert.Equal(TableGoTo.NotThisTable, table.GoTo(TableEntities.Cell("caps", "A-02", "Length")));
                Assert.Equal(TableGoTo.Gone, table.GoTo(TableEntities.Cell("piles", "B-09", "Length")));
                Assert.Same(before, table.Editor.CurrentCell);

                // A row the table's filter hides.
                table.ShowOnly(row => row["Pile"].Text != "A-02");
                before = table.Editor.CurrentCell;
                Assert.Equal(TableGoTo.Hidden, table.GoTo(TableEntities.Cell("piles", "A-02", "Length")));
                Assert.Same(before, table.Editor.CurrentCell);
            });
        }

        [Fact]
        public void A_subject_with_no_row_to_find_goes_to_its_column_and_never_answers_gone()
        {
            // #1438 round 2: a row whose key cell is blank, a column, and a table are each found, never "no longer" there.
            With(table =>
            {
                Assert.Equal(TableGoTo.Shown, table.GoTo(TableEntities.Cell("piles", "", "Length")));
                Assert.Equal("Length", table.Editor.CurrentCell.OwningColumn.Name);
                Assert.True(string.IsNullOrEmpty(PileAt(table.Editor.CurrentCell)));
                Assert.Equal(1, table.Editor.CurrentCell.RowIndex);

                Assert.Equal(TableGoTo.Shown, table.GoTo(TableEntities.Cell("piles", "A-03", "Pile")));
                Assert.Equal(TableGoTo.Shown, table.GoTo(TableEntities.Column("piles", "Length")));
                Assert.Equal("Length", table.Editor.CurrentCell.OwningColumn.Name);
                Assert.Equal("A-03", PileAt(table.Editor.CurrentCell));

                DataGridViewCell before = table.Editor.CurrentCell;
                Assert.Equal(TableGoTo.Shown, table.GoTo(TableEntities.Table("piles")));
                Assert.Same(before, table.Editor.CurrentCell);
            }, PilesOf("A-01", null, "A-03"));

            // No shown row has a blank key: the column, in the current row.
            With(table =>
            {
                Assert.Equal(TableGoTo.Shown, table.GoTo(TableEntities.Cell("piles", "A-02", "Pile")));
                Assert.Equal(TableGoTo.Shown, table.GoTo(TableEntities.Row("piles", "")));
                Assert.Equal("A-02", PileAt(table.Editor.CurrentCell));
                Assert.Equal(TableGoTo.Shown, table.GoTo(TableEntities.Cell("piles", "", "Length")));
                Assert.Equal("Length", table.Editor.CurrentCell.OwningColumn.Name);
                Assert.Equal("A-02", PileAt(table.Editor.CurrentCell));
            });
        }

        [Fact]
        public void A_table_still_being_read_answers_reading()
        {
            With(table =>
            {
                table.BeginLoading();
                Assert.Equal(TableGoTo.Reading, table.GoTo(TableEntities.Cell("piles", "A-02", "Length")));
            });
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

        [Fact]
        public void A_column_no_line_of_a_record_names_is_in_view_and_never_gone()
        {
            var settings = new TableSchema("settings", "Settings", new string[0], new[]
            {
                new ColumnSpec("Cover", ColumnType.Number, false),
                new ColumnSpec("Note", ColumnType.Text, false),
            }, new TableSheetLayout("Settings"));
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(settings.TableId, settings.DefaultName, TableSheetLayout.HeaderRow, new[] { "Cover", "Note" },
                      new[] { new[] { CellValue.FromNumber(75), CellValue.FromText("site") } });
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi(), new FakeControlThemeApi()))
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(800, 400) })
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                TableView table = view.CreateTable(settings);
                table.Dock = DockStyle.Fill;
                form.Controls.Add(table);
                IntPtr made = form.Handle;
                table.ShowAsRecord(new[] { new RecordSection("Bars", null, new[] { RecordRow.Column("Cover", null) }) });
                table.Bind(store.Read(settings).Snapshot);

                // Note is the table's column, and no line of the record names it: the record is in view, and the row is
                // not "no longer" there (#1438 round 3).
                Assert.Equal(TableGoTo.Shown, table.GoTo(TableEntities.Column("settings", "Note")));
                Assert.Equal(TableGoTo.Shown, table.GoTo(TableEntities.Column("settings", "Cover")));
            }
        }
    }
}
