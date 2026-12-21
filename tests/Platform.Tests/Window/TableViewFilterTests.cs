using System;
using System.Collections.Generic;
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
    /// A window table that shows only the rows a filter accepts (<see cref="TableView.ShowOnly"/>), a column the page fills
    /// itself (<see cref="TableView.SetFilled"/>) and a new row's values and place (<see cref="NewRowFill"/>): the platform
    /// pieces RebarX's Cage needs (#1299 part a, #1333). The view is never shown: handles are made, nothing is drawn on
    /// screen, and the store is in memory, as in <see cref="TableEditsTests"/>.
    /// </summary>
    public class TableViewFilterTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);

        /// <summary>The zones' header sits on sheet row 5, so the four zones sit on rows 6 to 9.</summary>
        private const int HeaderRow = 5;

        private static readonly TableSchema Zones = new TableSchema("zones", "Zones", new[] { "Type", "No." }, new[]
        {
            new ColumnSpec("Type", ColumnType.Text, true),
            new ColumnSpec("No.", ColumnType.Number, true),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Zones"));

        private static CellValue T(string s) => CellValue.FromText(s);

        private static CellValue N(double d) => CellValue.FromNumber(d);

        /// <summary>The zones (A, 1, 100), (B, 1, 200), (A, 2, 300) and (B, 2, 400), on sheet rows 6 to 9.</summary>
        private static readonly CellValue[][] FourZones =
        {
            new[] { T("A"), N(1), N(100) },
            new[] { T("B"), N(1), N(200) },
            new[] { T("A"), N(2), N(300) },
            new[] { T("B"), N(2), N(400) },
        };

        /// <summary>The values a page fills a row with: the zone (A, 3).</summary>
        private static Dictionary<string, CellValue> Filled() =>
            new Dictionary<string, CellValue> { ["Type"] = T("A"), ["No."] = N(3) };

        /// <summary>The pieces one test works with: the store, the service, the view and its grid.</summary>
        private sealed class Rig
        {
            public KeptStore Store;
            public EditService Edits;
            public TableView View;

            public TableEditor Editor => View.Editor;

            /// <summary>The sheet rows of the rows shown, in the grid's order; 0 for a row the window added.</summary>
            public int[] SheetRows => Editor.EditorRows.Select(r => r.SheetRow).ToArray();

            /// <summary>How many writes, inserts and deletes were asked of the store.</summary>
            public int Calls => Store.Inner.Calls;

            /// <summary>The table as the store holds it now.</summary>
            public TableSnapshot Stored => Store.Read(Zones).Snapshot;

            /// <summary>Shows only the zones of <paramref name="type"/>, as RebarX's Cage shows one pile type.</summary>
            public void ShowOnly(string type) => View.ShowOnly(v => v["Type"] == T(type));

            /// <summary>The store answers the next <paramref name="count"/> calls with <paramref name="outcome"/>.</summary>
            public void Fail(WriteOutcome outcome, int count = 1) => Store.Inner.FailNext(outcome, count);

            /// <summary>Opens Windows' editor on a cell, types into it, and commits it, as Enter does.</summary>
            public void Type(int row, string column, string text)
            {
                Editor.CurrentCell = Editor.Rows[row].Cells[column];
                Assert.True(Editor.BeginEdit(true));
                Editor.EditingControl.Text = text;
                Editor.NotifyCurrentCellDirty(true);
                Assert.True(Editor.EndEdit());
            }
        }

        /// <summary>
        /// The in-memory store behind a door that keeps what it was asked: each write's cells, and each insert's place and
        /// values, so a test reads the batch the table sent.
        /// </summary>
        private sealed class KeptStore : ITableStore
        {
            public readonly InMemoryTableStore Inner = new InMemoryTableStore(TextHasher.Instance);
            public readonly List<IReadOnlyList<CellWrite>> Writes = new List<IReadOnlyList<CellWrite>>();
            public readonly List<int> Positions = new List<int>();
            public readonly List<IReadOnlyDictionary<string, CellValue>> Inserts = new List<IReadOnlyDictionary<string, CellValue>>();

            public ReadResult Read(TableSchema schema) => Inner.Read(schema);

            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
            {
                Writes.Add(writes);
                return Inner.Write(schema, writes);
            }

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
            {
                Positions.Add(position);
                Inserts.AddRange(rows);
                return Inner.InsertRows(schema, position, rows);
            }

            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows) => Inner.DeleteRows(schema, rows);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The row filter

        [Fact]
        public void TableView_Filter_ShowsOnlyAcceptedRows()
        {
            With(rig =>
            {
                rig.View.ShowNewRowLine = true;
                int four = rig.View.GetPreferredSize(new Size(4000, 0)).Height;

                rig.ShowOnly("A");

                // Two zones of type A, each the sheet table's own row, and the «*» row after them.
                Assert.Equal(new[] { 6, 8, 0 }, rig.SheetRows);
                Assert.Equal(new[] { "A", "A" }, rig.Editor.EditorRows.Take(2).Select(r => r["Type"].Text));
                Assert.Equal(new[] { N(100), N(300) }, rig.Editor.EditorRows.Take(2).Select(r => r["Length"]));
                Assert.Same(rig.Editor.NewRowLine, rig.Editor.EditorRows[2]);
                // The height a page gives the table follows the rows shown.
                int rows = rig.Editor.Rows.GetRowsHeight(DataGridViewElementStates.Visible);
                int shown = rig.View.GetPreferredSize(new Size(4000, 0)).Height;
                Assert.Equal(rig.Editor.ColumnHeadersHeight + rows, shown);
                Assert.True(shown < four);
            }, attach: false);
        }

        [Fact]
        public void TableView_Filter_KeepsRowRefsOfTheWholeTable()
        {
            With(rig =>
            {
                rig.ShowOnly("A");
                Assert.Equal(new[] { 6, 8 }, rig.SheetRows);

                // The second row shown is (A, 2) on sheet row 8, not the zone on the table's second row.
                rig.Type(1, "Length", "350");

                CellWrite set = Assert.Single(Assert.Single(rig.Store.Writes));
                Assert.Equal("A / 2", TableReading.DisplayKey(set.Row.Key));
                Assert.Equal(8, set.Row.SheetRow);
                Assert.Equal("Length", set.Header);
                Assert.Equal(N(350), set.Value);
                Assert.Equal(N(350), rig.Stored.Rows.Single(r => r.SheetRow == 8)["Length"]);
                Assert.Equal(N(200), rig.Stored.Rows.Single(r => r.SheetRow == 7)["Length"]);
                Assert.Equal(N(400), rig.Stored.Rows.Single(r => r.SheetRow == 9)["Length"]);

                // The read that follows keeps the filter.
                Application.DoEvents();
                Assert.Equal(new[] { 6, 8 }, rig.SheetRows);
                Assert.Equal(N(350), rig.Editor.EditorRows[1]["Length"]);
            });
        }

        [Fact]
        public void TableView_Filter_Null_ShowsEveryRow()
        {
            With(rig =>
            {
                rig.ShowOnly("A");
                Assert.Equal(new[] { 6, 8 }, rig.SheetRows);

                rig.View.ShowOnly(null);

                Assert.Equal(new[] { 6, 7, 8, 9 }, rig.SheetRows);
                Assert.Equal(new[] { "A", "B", "A", "B" }, rig.Editor.EditorRows.Select(r => r["Type"].Text));
                Assert.False(rig.View.ShowsEmpty);
            }, attach: false);
        }

        [Fact]
        public void TableView_Filter_BeforeBind_AppliesAtBind()
        {
            With(rig =>
            {
                rig.ShowOnly("B");
                // Before any read the filter is only kept.
                Assert.Equal(0, rig.Editor.RowCount);

                rig.View.Bind(rig.Edits.Current.Tables[Zones.TableId]);

                Assert.Equal(new[] { 7, 9 }, rig.SheetRows);
            }, attach: false, bound: false);

            // And while the table is being read: the read that comes applies it, and the skeleton stays until then.
            With(rig =>
            {
                rig.View.BeginLoading();
                rig.ShowOnly("B");
                Assert.True(rig.Editor.IsLoading);
                Assert.Equal(0, rig.Editor.RowCount);
                Assert.False(rig.View.CanAddRow);

                rig.View.Bind(rig.Edits.Current.Tables[Zones.TableId]);

                Assert.Equal(new[] { 7, 9 }, rig.SheetRows);
            }, attach: false);
        }

        [Fact]
        public void TableView_Filter_NoRowAccepted_ShowsEmpty()
        {
            With(rig =>
            {
                rig.ShowOnly("C");

                Assert.Equal(0, rig.Editor.RowCount);
                Assert.True(rig.View.ShowsEmpty);

                // The «*» row alone stays under the empty state, as it does in a table with no row.
                rig.View.ShowNewRowLine = true;
                Assert.Equal(1, rig.Editor.RowCount);
                Assert.True(rig.View.ShowsEmpty);

                rig.View.ShowOnly(null);
                Assert.Equal(new[] { 6, 7, 8, 9, 0 }, rig.SheetRows);
                Assert.False(rig.View.ShowsEmpty);
            }, attach: false);
        }

        [Fact]
        public void TableView_Filter_KeepsRowsTheWindowAdded()
        {
            With(rig =>
            {
                rig.View.ShowNewRowLine = true;
                rig.View.AddRow();
                TableEditorRow added = rig.Editor.EditorRows[4];

                rig.ShowOnly("B");

                // The zones of type B, then the row the window added and the «*» row: no filter touches those.
                Assert.Equal(new[] { 7, 9, 0, 0 }, rig.SheetRows);
                Assert.Same(added, rig.Editor.EditorRows[2]);
                Assert.True(added.IsNew);
                Assert.Same(rig.Editor.NewRowLine, rig.Editor.EditorRows[3]);
            });
        }

        [Fact]
        public void TableView_Filter_ProblemOnHiddenRow_ListedAbove()
        {
            // Text where a number belongs: the read's problem stands on sheet row 7, the zone (B, 1).
            CellValue[][] zones =
            {
                FourZones[0], new[] { T("B"), N(1), T("x") }, FourZones[2], FourZones[3],
            };
            With(rig =>
            {
                TableProblem problem = Assert.Single(rig.Edits.Current.Tables[Zones.TableId].Problems);
                Assert.Equal(7, problem.SheetRow);
                Assert.Equal("B / 1", TableReading.DisplayKey(problem.Key));
                // On the whole table it stands on its cell.
                Assert.Empty(rig.Editor.TableProblems);
                Assert.Equal("Error: " + problem.Message, rig.Editor.Rows[1].Cells["Length"].ErrorText);

                rig.ShowOnly("A");

                // Hidden with its row: listed above the table, on no cell and in no row header.
                Assert.Same(problem, Assert.Single(rig.Editor.TableProblems));
                Assert.Equal(new[] { 6, 8 }, rig.SheetRows);
                Assert.All(rig.Editor.Rows.Cast<DataGridViewRow>().SelectMany(r => r.Cells.Cast<DataGridViewCell>()),
                           c => Assert.Equal(string.Empty, c.ErrorText));
                Assert.All(rig.Editor.Rows.Cast<DataGridViewRow>(), r => Assert.Equal(string.Empty, r.ErrorText));

                rig.ShowOnly("B");

                // Shown again, it is on its cell and no longer the table's.
                Assert.Empty(rig.Editor.TableProblems);
                Assert.Equal(new[] { 7, 9 }, rig.SheetRows);
                Assert.Equal("Error: " + problem.Message, rig.Editor.Rows[0].Cells["Length"].ErrorText);
            }, rows: zones, attach: false);
        }

        [Fact]
        public void TableView_Filter_AnswerForHiddenRow_DoesNothing()
        {
            With(rig =>
            {
                TableEditorRow b1 = rig.Editor.EditorRows[1];
                rig.Fail(WriteOutcome.Busy);
                rig.Type(1, "Length", "9");
                Assert.Single(rig.Edits.Pending);

                rig.ShowOnly("A");
                Assert.Equal(new[] { 6, 8 }, rig.SheetRows);

                // Excel writes it: the wait ends on a row the grid no longer shows, and nothing is thrown.
                Assert.Equal(0, rig.Edits.RetryPending());
                Assert.Empty(rig.Edits.Pending);
                Assert.Equal(N(9), rig.Stored.Rows.Single(r => r.SheetRow == 7)["Length"]);
                // No answer reaches such a row, and none leaves anything behind.
                Assert.False(rig.Editor.SetPending(b1, "Length", true));
                Assert.False(rig.Editor.EndPending(b1, "Length"));
                Assert.False(rig.Editor.SetRowPending(b1, RowPending.Deleted));
                Assert.False(rig.Editor.ShowConflict(b1, "Length", N(1), "Changed in Excel."));
                Assert.False(rig.Editor.ShowRefusedDelete(b1, "The row is locked."));
                Assert.False(rig.Editor.EndRowDeleted(b1));
                // An added row that left the grid is the same.
                rig.View.ShowNewRowLine = true;
                TableEditorRow star = rig.Editor.NewRowLine;
                rig.View.ShowNewRowLine = false;
                Assert.False(rig.Editor.EndRowAdded(star, new RowRef(string.Empty, 20)));
                Assert.Equal(new[] { 6, 8 }, rig.SheetRows);
            });

            // Refused as well: Excel's words reach no cell, and the row shows the sheet again once it is shown.
            With(rig =>
            {
                rig.Fail(WriteOutcome.Busy);
                rig.Type(1, "Length", "9");
                rig.ShowOnly("A");
                rig.Fail(WriteOutcome.Conflict);

                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();
                Assert.Equal(new[] { 6, 8 }, rig.SheetRows);

                rig.View.ShowOnly(null);
                Assert.Equal(new[] { 6, 7, 8, 9 }, rig.SheetRows);
                Assert.Equal(N(200), rig.Editor.EditorRows[1]["Length"]);
                Assert.Equal(string.Empty, rig.Editor.Rows[1].Cells["Length"].ErrorText);
            });
        }

        // ---------------------------------------------------------------------------------------------------------------
        // A column the page fills

        [Fact]
        public void SetFilled_ReadOnly_ItalicAndRefusesPaste()
        {
            With(rig =>
            {
                rig.View.SetFilled("Type");
                DataGridViewColumn type = rig.Editor.Columns["Type"];
                DataGridViewCell cell = rig.Editor.Rows[0].Cells["Type"];
                Assert.True(type.ReadOnly);
                Assert.False(rig.Editor.Columns["No."].ReadOnly);

                DataGridViewCellStyle Style(string column)
                {
                    DataGridViewCell c = rig.Editor.Rows[0].Cells[column];
                    return rig.Editor.FormatCell(c.ColumnIndex, 0, c.Value, new DataGridViewCellStyle(c.InheritedStyle)).CellStyle;
                }
                Assert.True(Style("Type").Font.Italic);
                Assert.False(Style("No.").Font.Italic);

                // A paste over it is refused as one over a derived column is, and changes nothing.
                rig.Editor.Words = new TableEditorWords { PasteOverDerived = "The page fills this column." };
                PasteRefusedEventArgs refused = null;
                rig.Editor.PasteRefused += (s, e) => refused = e;
                rig.Editor.CurrentCell = cell;
                Assert.False(rig.Editor.PasteText("B"));
                Assert.Equal("Type", refused.Header);
                Assert.Equal("The page fills this column.", refused.Message);
                Assert.Equal("Error: The page fills this column.", cell.ErrorText);
                Assert.Equal(T("A"), (CellValue)cell.Value);

                // Add puts the cursor in the first cell that takes input.
                rig.View.AddRow();
                Assert.Equal("No.", rig.Editor.Columns[rig.Editor.CurrentCell.ColumnIndex].Name);

                // A table that cannot be changed now and can again keeps the column read-only.
                rig.Editor.SetReadOnly("The workbook is read-only.");
                rig.Editor.SetReadOnly(null);
                Assert.True(type.ReadOnly);
                Assert.False(rig.Editor.Columns["No."].ReadOnly);
                Assert.False(rig.Editor.Columns["Length"].ReadOnly);
            }, attach: false);
        }

        [Fact]
        public void SetFilled_UnknownColumn_Throws()
        {
            With(rig =>
            {
                Assert.Throws<ArgumentNullException>(() => rig.View.SetFilled(null));
                Assert.Throws<ArgumentException>(() => rig.View.SetFilled("Nope"));

                // Only a column of the table is filled, not one the window derives.
                rig.View.AddDerived(new DerivedColumn("Twice", "Length", rows => rows.Select(r => CellValue.Empty).ToList()));
                Assert.Throws<ArgumentException>(() => rig.View.SetFilled("Twice"));

                // A header is matched trimmed and ignoring case.
                rig.View.SetFilled(" length ");
                Assert.True(rig.Editor.Columns["Length"].ReadOnly);
            }, attach: false);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // A new row's values and place

        [Fact]
        public void NewRowFill_FillsValuesAndPlace()
        {
            TableSnapshot seen = null;
            With(rig =>
            {
                int edited = 0, committed = 0;
                rig.Editor.CellEdited += (s, e) => edited++;
                rig.Editor.EditsCommitted += (s, e) => committed++;
                rig.View.AddRow();
                TableEditorRow added = rig.Editor.EditorRows[4];

                rig.Type(4, "Length", "50");

                // One insert, before the third zone, holding the typed value and the page's.
                Assert.Equal(2, Assert.Single(rig.Store.Positions));
                IReadOnlyDictionary<string, CellValue> insert = Assert.Single(rig.Store.Inserts);
                Assert.Equal(3, insert.Count);
                Assert.Equal(N(50), insert["Length"]);
                Assert.Equal(T("A"), insert["Type"]);
                Assert.Equal(N(3), insert["No."]);
                Assert.Equal(1, rig.Calls);
                // The page was given the table as the service last read it, before the row went in.
                Assert.Equal(Zones.TableId, seen.TableId);
                Assert.Equal(4, seen.BodyRowCount);
                Assert.Equal(4, seen.Rows.Count);
                RowSnapshot row = rig.Stored.Rows[2];
                Assert.Equal(8, row.SheetRow);
                Assert.Equal("A / 3", TableReading.DisplayKey(row.Key));
                Assert.Equal(N(50), row["Length"]);
                Assert.Equal(new[] { 6, 7, 8, 9, 10 }, rig.Stored.Rows.Select(r => r.SheetRow));
                // The grid holds the page's values too, and no edit was raised for them.
                Assert.Equal(T("A"), added["Type"]);
                Assert.Equal(N(3), added["No."]);
                Assert.Equal(T("A"), (CellValue)rig.Editor.Rows[4].Cells["Type"].Value);
                Assert.Equal(1, edited);
                Assert.Equal(0, committed);
                // So once the insert is written no Set follows it: a filled cell is never blanked.
                Application.DoEvents();
                Assert.Equal(1, rig.Calls);
                Assert.Empty(rig.Store.Writes);
                row = rig.Stored.Rows[2];
                Assert.Equal(T("A"), row["Type"]);
                Assert.Equal(N(3), row["No."]);
                Assert.Equal(N(50), row["Length"]);
                Assert.Same(added, rig.Editor.EditorRows[2]);
                Assert.False(added.IsNew);
            }, fill: t =>
            {
                seen = t;
                return new NewRowFill(Filled(), 2);
            });
        }

        [Fact]
        public void NewRowFill_OnlyFilledValues_SendsNothing()
        {
            With(rig =>
            {
                rig.View.AddRow();
                Assert.Equal(0, rig.Calls);

                // Enter on a blank cell is no value: a row that would hold only the page's values is not sent.
                rig.Type(4, "Length", string.Empty);
                Application.DoEvents();

                Assert.Equal(0, rig.Calls);
                Assert.Empty(rig.Store.Inserts);
                Assert.Equal(4, rig.Stored.Rows.Count);
                Assert.True(rig.Editor.EditorRows[4]["Type"].IsBlank);
            }, fill: t => new NewRowFill(Filled(), 0));
        }

        [Theory]
        [InlineData(99)]
        [InlineData(-1)]
        public void NewRowFill_PositionOutOfRange_GoesAtTheEnd(int position)
        {
            With(rig =>
            {
                rig.View.AddRow();
                rig.Type(4, "Length", "50");

                // The table's end, its four rows counted from 0.
                Assert.Equal(4, Assert.Single(rig.Store.Positions));
                RowSnapshot row = rig.Stored.Rows[4];
                Assert.Equal(10, row.SheetRow);
                Assert.Equal("A / 3", TableReading.DisplayKey(row.Key));
                Assert.Equal(N(50), row["Length"]);
            }, fill: t => new NewRowFill(Filled(), position));
        }

        [Fact]
        public void NewRowFill_Null_InsertsAtTheEndAsToday()
        {
            With(rig =>
            {
                rig.View.AddRow();
                rig.Type(4, "Length", "50");

                Assert.Equal(4, Assert.Single(rig.Store.Positions));
                IReadOnlyDictionary<string, CellValue> insert = Assert.Single(rig.Store.Inserts);
                Assert.Single(insert);
                Assert.Equal(N(50), insert["Length"]);
                Assert.Equal(10, rig.Stored.Rows[4].SheetRow);
                Assert.True(rig.Editor.EditorRows[4]["Type"].IsBlank);
            });

            // A fill that gives nothing for a row is as no fill.
            With(rig =>
            {
                rig.View.AddRow();
                rig.Type(4, "Length", "50");

                Assert.Equal(4, Assert.Single(rig.Store.Positions));
                Assert.Single(Assert.Single(rig.Store.Inserts));
            }, fill: t => null);

            Assert.Throws<ArgumentNullException>(() => new NewRowFill(null, 0));
        }

        // ---------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The zones (the four unless <paramref name="rows"/> says otherwise) in an in-memory store, read by a service, in a
        /// window table that is never shown: bound unless <paramref name="bound"/> is false, and attached to the service
        /// unless <paramref name="attach"/> is false, with the page's <paramref name="fill"/> where one is given. The handles
        /// are made, so a post runs at the next DoEvents.
        /// </summary>
        private static void With(Action<Rig> act, CellValue[][] rows = null, bool attach = true, bool bound = true,
                                 Func<TableSnapshot, NewRowFill> fill = null)
        {
            var store = new KeptStore();
            store.Inner.Add(Zones.TableId, Zones.DefaultName, HeaderRow, Zones.Columns.Select(c => c.Header).ToArray(), rows ?? FourZones);
            var edits = new EditService(new[] { Zones }, store, TextHasher.Instance);
            edits.Reload();
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi(), new FakeControlThemeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                TableView table = view.CreateTable(Zones);
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(800, 400) })
                {
                    table.Dock = DockStyle.Fill;
                    form.Controls.Add(table);
                    IntPtr made = form.Handle;
                    IntPtr own = table.Handle;
                    if (bound) table.Bind(edits.Current.Tables[Zones.TableId]);
                    var rig = new Rig { Store = store, Edits = edits, View = table };
                    if (!attach)
                    {
                        act(rig);
                        return;
                    }
                    using (TableEdits.Attach(table, edits, Zones.TableId, fill))
                    {
                        act(rig);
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
