using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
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
    /// A table's own Add button in its caption line, and its «*» new-row line (#1277 part 3, #1285 rules 4 and 6). The view is
    /// never shown: handles are made, nothing is drawn on screen, and the store is in memory, as in <see cref="TableEditsTests"/>.
    /// </summary>
    public class TableViewAddTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);

        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        private static CellValue T(string s) => CellValue.FromText(s);

        private static CellValue N(double d) => CellValue.FromNumber(d);

        [Fact]
        public void SetAdd_ShowsTheButton_PressAddsRow()
        {
            With((store, edits, view) =>
            {
                int without = view.GetPreferredSize(new Size(800, 0)).Height;
                view.SetAdd("Add pile");

                Button add = view.AddButton;
                Assert.NotNull(add);
                Assert.Equal("Add pile", add.Text);
                // In the caption line, which shows with no caption of its own, right of where a caption stands.
                Assert.Same(view.CaptionControl, add.Parent);
                Assert.Null(view.Caption);
                Assert.True(view.GetPreferredSize(new Size(800, 0)).Height > without);
                Assert.Equal(view.CaptionControl.ClientSize.Width - add.Width, add.Left);

                Press(add);

                Assert.Equal(3, view.Editor.RowCount);
                TableEditorRow added = view.Editor.EditorRows[2];
                Assert.True(added.IsNew);
                Assert.Equal(2, view.Editor.CurrentCell.RowIndex);
                // A press sends nothing: the row is the window's until it has a value.
                Assert.Equal(0, store.Calls);
            }, attach: false);
        }

        // #1916: the row added in the window goes on as the row typed once Excel holds it, until the cursor leaves it.
        [Fact]
        public void TypedRow_IsTheRowAddedHere_UntilTheCursorLeavesIt_AndNotAgain()
        {
            With((store, edits, view) =>
            {
                var told = new List<int>();
                view.TypedRowChanged += (s, e) => told.Add(view.TypedRow);
                view.AddRow();
                Assert.Equal(0, view.TypedRow);              // Excel does not hold it yet
                Type(view, 2, "Pile", "P9");
                Application.DoEvents();
                TableEditorRow added = view.Editor.EditorRows[2];
                Assert.False(added.IsNew);
                Assert.Equal(added.SheetRow, view.TypedRow);

                view.Editor.CurrentCell = view.Editor.Rows[0].Cells[0];
                Assert.Equal(0, view.TypedRow);
                // Come back to, it is a row like any other.
                view.Editor.CurrentCell = view.Editor.Rows[2].Cells[1];
                Assert.Equal(0, view.TypedRow);
                Assert.Equal(new[] { added.SheetRow, 0 }, told);
            });
        }

        [Fact]
        public void EndTypedRow_EndsIt_ThoughTheCursorStays()
        {
            With((store, edits, view) =>
            {
                view.AddRow();
                Type(view, 2, "Pile", "P9");
                Application.DoEvents();
                Assert.NotEqual(0, view.TypedRow);

                view.EndTypedRow();
                Assert.Equal(0, view.TypedRow);
                view.Editor.CurrentCell = view.Editor.Rows[2].Cells[1];
                Type(view, 2, "Length", "12");
                Application.DoEvents();
                Assert.Equal(0, view.TypedRow);
            });
        }

        // A view with no findings to leave them to still shows a read's own problems.
        [Theory]
        [InlineData(false, false, true)]
        [InlineData(true, false, true)]
        [InlineData(false, true, true)]
        [InlineData(true, true, false)]
        public void LeavesRowsToFindings_OnlyWhereItFollowsThem(bool leaves, bool follows, bool marked)
        {
            With((store, edits, view) =>
            {
                view.LeavesRowsToFindings = leaves;
                if (follows) view.Follow(new NoFindings());
                view.Bind(edits.Current.Tables["piles"]);

                Assert.Equal(marked, view.Editor.Rows[0].Cells["Length"].ErrorText.Length > 0);
            }, attach: false, rows: new[] { new[] { T("P1"), T("abc") } });
        }

        private sealed class NoFindings : mbi.platform.validation.IFindingsView
        {
            public mbi.platform.validation.FindingSet Current => mbi.platform.validation.FindingSet.Empty;

            public event EventHandler<mbi.platform.validation.FindingsChanged> Changed { add { } remove { } }
        }

        [Fact]
        public void SetAdd_Null_RemovesIt()
        {
            With((store, edits, view) =>
            {
                int without = view.GetPreferredSize(new Size(800, 0)).Height;
                view.SetAdd("Add pile");
                view.SetAdd(null);

                Assert.Null(view.AddButton);
                Assert.Empty(view.CaptionControl.Controls);
                Assert.Equal(without, view.GetPreferredSize(new Size(800, 0)).Height);

                // A caption keeps its line, and the button goes from beside it.
                view.Caption = "Spiral";
                view.SetAdd("Add zone");
                view.SetAdd(string.Empty);
                Assert.Null(view.AddButton);
                Assert.Equal("Spiral", view.Caption);
            }, attach: false);
        }

        [Fact]
        public void Caption_AndAdd_KeepFontsTheyCanDrawWith()
        {
            // #1357 fault 4: WinForms' Control.Font keeps its font when it is given an equal one, so the caption's font, made
            // again for the Add button, a theme or a DPI, was the one disposed, and the Cage page's headings painted as red X
            // boxes. The same DPI passed twice did as much to the Add button's font.
            With((store, edits, view) =>
            {
                view.Caption = "Spiral";
                view.SetAdd("Add zone");
                AssertDraws(view.CaptionControl);
                Assert.True(view.CaptionControl.Font.Bold);

                view.ApplyTheme(Light);
                AssertDraws(view.CaptionControl);

                view.ApplyDpi(96);
                view.ApplyDpi(96);
                AssertDraws(view.CaptionControl);
                AssertDraws(view.AddButton);
                view.ApplyTheme(Light);

                view.ApplyDpi(144);
                AssertDraws(view.CaptionControl);
                AssertDraws(view.AddButton);
                Assert.True(view.CaptionControl.Font.Bold);
            }, attach: false);
        }

        [Fact]
        public void NewRowLine_AlwaysOneStarRow_AfterInsertAndRebind()
        {
            With((store, edits, view) =>
            {
                Assert.False(view.ShowNewRowLine);
                Assert.Equal(2, view.Editor.RowCount);

                view.ShowNewRowLine = true;
                AssertOneStarAtTheEnd(view, 3);

                // The star takes a value: it goes as InsertRow, and a fresh star follows it.
                Type(view, 2, "Pile", "C-01");
                Assert.Equal(1, store.Calls);
                Assert.Equal(3, store.Read(Piles).Snapshot.Rows.Count);
                Application.DoEvents();
                AssertOneStarAtTheEnd(view, 4);
                Assert.False(view.Editor.EditorRows[2].IsNew);
                Assert.Equal("C-01", view.Editor.EditorRows[2].Key);
                Assert.Null(view.Editor.Rows[2].HeaderCell.Value);

                // A rebind keeps exactly one, at the end.
                view.Bind(edits.Current.Tables[Piles.TableId]);
                AssertOneStarAtTheEnd(view, 4);
                view.Bind(edits.Current.Tables[Piles.TableId]);
                AssertOneStarAtTheEnd(view, 4);

                // A row the Add makes goes before the star.
                view.AddRow();
                AssertOneStarAtTheEnd(view, 5);
                Assert.True(view.Editor.EditorRows[3].IsNew);
                Assert.Equal(3, view.Editor.CurrentCell.RowIndex);

                // A star deleted comes back.
                Assert.True(view.Editor.PrepareMenu(4));
                view.Editor.RowMenu.Items[0].PerformClick();
                Application.DoEvents();
                AssertOneStarAtTheEnd(view, 5);

                // Off: the star goes.
                view.ShowNewRowLine = false;
                Assert.Equal(4, view.Editor.RowCount);
                Assert.All(view.Editor.Rows.Cast<DataGridViewRow>(), r => Assert.Null(r.HeaderCell.Value));
            });
        }

        [Fact]
        public void NewRowLine_SendsNothingUntilAValue()
        {
            With((store, edits, view) =>
            {
                view.ShowNewRowLine = true;

                // Enter on a blank cell of the star is no value.
                Type(view, 2, "Length", string.Empty);
                Application.DoEvents();
                Assert.Equal(0, store.Calls);
                AssertOneStarAtTheEnd(view, 3);

                Type(view, 2, "Length", "9");
                Assert.Equal(1, store.Calls);
                Application.DoEvents();
                AssertOneStarAtTheEnd(view, 4);
            });

            // A table with no row: the empty state shows over the star alone, and goes with the first row added.
            With((store, edits, view) =>
            {
                view.ShowNewRowLine = true;
                Assert.Equal(1, view.Editor.RowCount);
                Assert.True(view.ShowsEmpty);
                Assert.Equal(0, store.Calls);

                view.AddRow();
                Assert.False(view.ShowsEmpty);
                AssertOneStarAtTheEnd(view, 2);
                Assert.Equal(0, store.Calls);
            }, rows: new CellValue[0][]);
        }

        [Fact]
        public void NewRowLine_ShowsNoDerivedValue_ThoughTheColumnGivesEveryRowOne()
        {
            // #1285 rule 6: the «*» row is not a row of the table yet, so a column the window derives shows nothing on it.
            // RebarX's one derived column, From–to, gives a blank row nothing anyway (#1377), so it cannot show the rule:
            // this column gives every row a 1, the star's included (#1562's gate).
            With((store, edits, view) =>
            {
                view.ShowNewRowLine = true;
                view.AddDerived(new DerivedColumn("Given", "Length", rows => rows.Select(r => N(1)).ToList()));
                AssertOneStarAtTheEnd(view, 3);
                Assert.Equal(N(1), view.Editor.Rows[0].Cells["Given"].Value);
                Assert.Equal(N(1), view.Editor.Rows[1].Cells["Given"].Value);
                Assert.Equal(CellValue.Empty, view.Editor.Rows[2].Cells["Given"].Value);

                // A rebind works the column out again, and the star still shows nothing.
                view.Bind(edits.Current.Tables[Piles.TableId]);
                AssertOneStarAtTheEnd(view, 3);
                Assert.Equal(CellValue.Empty, view.Editor.Rows[2].Cells["Given"].Value);
            });
        }

        [Fact]
        public void ReadOnly_HasNoStar_AndAddDoesNothing_UntilItCanBeChangedAgain()
        {
            // #1318's gate, tests SHOULD-4: a table that cannot be changed has no «*» row, and its Add adds nothing.
            With((store, edits, view) =>
            {
                view.SetAdd("Add pile");
                view.ShowNewRowLine = true;
                AssertOneStarAtTheEnd(view, 3);

                view.Editor.SetReadOnly("The workbook is read-only.");
                Assert.Equal(2, view.Editor.RowCount);
                Assert.Null(view.Editor.NewRowLine);
                Assert.All(view.Editor.Rows.Cast<DataGridViewRow>(), r => Assert.Null(r.HeaderCell.Value));
                Assert.False(view.CanAddRow);
                Press(view.AddButton);
                Assert.Equal(2, view.Editor.RowCount);
                // A read while it cannot be changed brings no star back.
                view.Bind(edits.Current.Tables[Piles.TableId]);
                Assert.Equal(2, view.Editor.RowCount);

                view.Editor.SetReadOnly(null);
                Assert.True(view.CanAddRow);
                AssertOneStarAtTheEnd(view, 3);
                Press(view.AddButton);
                AssertOneStarAtTheEnd(view, 4);
                Assert.Equal(0, store.Calls);
            });
        }

        [Fact]
        public void WhileRead_HasNoStar_AndAddDoesNothing_UntilTheRead()
        {
            // #1318's gate, tests SHOULD-4: a table being read has no «*» row, and its Add adds nothing.
            With((store, edits, view) =>
            {
                view.SetAdd("Add pile");
                view.BeginLoading();
                view.ShowNewRowLine = true;
                Assert.Equal(0, view.Editor.RowCount);
                Assert.False(view.CanAddRow);
                Press(view.AddButton);
                Assert.Equal(0, view.Editor.RowCount);

                view.Bind(edits.Current.Tables[Piles.TableId]);
                Assert.True(view.CanAddRow);
                AssertOneStarAtTheEnd(view, 3);
            });
        }

        private static void AssertOneStarAtTheEnd(TableView view, int rows)
        {
            Assert.Equal(rows, view.Editor.RowCount);
            DataGridViewRow[] grid = view.Editor.Rows.Cast<DataGridViewRow>().ToArray();
            Assert.Equal(new[] { TableEditor.NewRowMark }, grid.Select(r => r.HeaderCell.Value as string).Where(v => v != null));
            Assert.Equal(TableEditor.NewRowMark, grid[grid.Length - 1].HeaderCell.Value);
            TableEditorRow star = view.Editor.EditorRows[rows - 1];
            Assert.Same(star, view.Editor.NewRowLine);
            Assert.True(star.IsNew);
            Assert.All(star.Values.Values, v => Assert.True(v.IsBlank));
        }

        /// <summary>Opens Windows' editor on a cell, types into it, and commits it, as Enter does.</summary>
        private static void Type(TableView view, int row, string column, string text)
        {
            TableEditor editor = view.Editor;
            editor.CurrentCell = editor.Rows[row].Cells[column];
            Assert.True(editor.BeginEdit(true));
            editor.EditingControl.Text = text;
            editor.NotifyCurrentCellDirty(true);
            Assert.True(editor.EndEdit());
        }

        // A control's font as WinForms draws with it, and a paint of the control as WM_PAINT does it: a disposed font throws
        // there ("Parameter is not valid"), which a shown window draws as a red X.
        private static void AssertDraws(Control control)
        {
            Assert.True(DeleteObject(control.Font.ToHfont()));
            using (var bitmap = new Bitmap(Math.Max(1, control.Width), Math.Max(1, control.Height)))
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                typeof(Control).GetMethod("OnPaint", BindingFlags.Instance | BindingFlags.NonPublic)
                               .Invoke(control, new object[] { new PaintEventArgs(graphics, new Rectangle(Point.Empty, bitmap.Size)) });
            }
        }

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteObject(IntPtr handle);

        // A click on a button of a view never shown: Windows' PerformClick asks for a button that can be selected.
        private static void Press(Button button) =>
            typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(button, new object[] { EventArgs.Empty });

        /// <summary>
        /// The piles (two unless given) in an in-memory store, read by a service, shown in a window table that is never shown,
        /// with the table attached unless asked otherwise. The handles are made, so a post runs at the next DoEvents.
        /// </summary>
        private static void With(Action<InMemoryTableStore, EditService, TableView> act, bool attach = true, CellValue[][] rows = null)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, Piles.Columns.Select(c => c.Header).ToArray(),
                      rows ?? new[] { new[] { T("A-01"), N(12) }, new[] { T("A-02"), N(14) } });
            var edits = new EditService(new[] { Piles }, store, TextHasher.Instance);
            edits.Reload();
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi(), new FakeControlThemeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                TableView table = view.CreateTable(Piles);
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(800, 400) })
                {
                    table.Dock = DockStyle.Fill;
                    form.Controls.Add(table);
                    IntPtr made = form.Handle;
                    IntPtr own = table.Handle;
                    table.Bind(edits.Current.Tables[Piles.TableId]);
                    if (!attach)
                    {
                        act(store, edits, table);
                        return;
                    }
                    using (TableEdits.Attach(table, edits, Piles.TableId))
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
