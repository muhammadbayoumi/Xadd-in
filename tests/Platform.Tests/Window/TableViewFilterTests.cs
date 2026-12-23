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
    /// pieces RebarX's Cage needs (#1299 part a, #1333). A row the filter hides is kept, off the grid, with its wait and
    /// Excel's refusals; a page's fill is given the rows already placed (<see cref="NewRowRead"/>). The view is never shown:
    /// handles are made, nothing is drawn on screen, and the store is in memory, as in <see cref="TableEditsTests"/>.
    /// </summary>
    public class TableViewFilterTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);

        /// <summary>The zones' header sits on sheet row 5, so the four zones sit on rows 6 to 9.</summary>
        private const int HeaderRow = 5;

        /// <summary>The store's words when it refuses a write as asked (<see cref="Rig.Fail"/>).</summary>
        private const string Refused = "Refused as asked (Conflict).";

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

        /// <summary>The zones (A, 1, "x"), (B, 1, 200), (A, 2, 300) and (B, 2, 400): text where a number belongs, the read's one problem, on sheet row 6.</summary>
        private static readonly CellValue[][] ZoneWithProblem =
        {
            new[] { T("A"), N(1), T("x") }, FourZones[1], FourZones[2], FourZones[3],
        };

        /// <summary>The zones as a record shows them: one section, their type and their length.</summary>
        private static readonly RecordSection[] ZoneRecord =
        {
            new RecordSection("Zone", null, new[] { RecordRow.Column("Type", null), RecordRow.Column("Length", null) }),
        };

        private const int ZoneType = 0;

        private const int ZoneLength = 1;

        /// <summary>The values a page fills a row with: the zone (A, 3).</summary>
        private static Dictionary<string, CellValue> Filled() =>
            new Dictionary<string, CellValue> { ["Type"] = T("A"), ["No."] = N(3) };

        /// <summary>
        /// The page's fill, as RebarX's Cage will give it: the zone of type A that comes next, its number one past the last
        /// A's in the read and among the rows placed (<see cref="NewRowRead.Placed"/>), placed after the last A of the read.
        /// A row already placed there is written first and goes above it (<see cref="NewRowFill.Position"/>), so the place
        /// stays the read's.
        /// </summary>
        private static NewRowFill NextA(NewRowRead read)
        {
            double no = 0;
            int after = 0;
            for (int i = 0; read.Table != null && i < read.Table.Rows.Count; i++)
            {
                RowSnapshot row = read.Table.Rows[i];
                if (row["Type"] != T("A")) continue;
                no = Math.Max(no, row["No."].Number);
                after = i + 1;
            }
            foreach (NewRowPlaced placed in read.Placed)
            {
                if (placed.Values["Type"] == T("A")) no = Math.Max(no, placed.Values["No."].Number);
            }
            return new NewRowFill(new Dictionary<string, CellValue> { ["Type"] = T("A"), ["No."] = N(no + 1) }, after);
        }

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

            /// <summary>The zones the store holds, by key as Excel shows it, in the sheet's order.</summary>
            public string[] Keys => Stored.Rows.Select(r => TableReading.DisplayKey(r.Key)).ToArray();

            /// <summary>Every cell the grid shows.</summary>
            public IEnumerable<DataGridViewCell> Cells => Editor.Rows.Cast<DataGridViewRow>().SelectMany(r => r.Cells.Cast<DataGridViewCell>());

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

            /// <summary>Whether a cell shows that it waits for Excel: the waiting fill, and the words on its tooltip.</summary>
            public bool Waiting(int row, string column)
            {
                DataGridViewCell cell = Editor.Rows[row].Cells[column];
                DataGridViewCellStyle style = Editor.FormatCell(cell.ColumnIndex, row, cell.Value, new DataGridViewCellStyle(cell.InheritedStyle)).CellStyle;
                return style.BackColor == Editor.Colours.WaitingBack && cell.ToolTipText == Editor.Words.Waiting;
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
            /// <summary>Makes the next insert throw, as a store that fails does.</summary>
            public bool ThrowNext;

            public ReadResult Read(TableSchema schema) => Inner.Read(schema);

            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
            {
                Writes.Add(writes);
                return Inner.Write(schema, writes);
            }

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
            {
                if (ThrowNext)
                {
                    ThrowNext = false;
                    throw new InvalidOperationException("The store failed.");
                }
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
                Assert.Equal(1 + rig.Editor.ColumnHeadersHeight + rows, shown); // 1: the card's edge above them (#1698)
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
                Assert.All(rig.Editor.Rows.Cast<DataGridViewRow>(), r => Assert.Equal(string.Empty, r.Cells[0].ErrorText));

                rig.ShowOnly("B");

                // Shown again, it is on its cell and no longer the table's.
                Assert.Empty(rig.Editor.TableProblems);
                Assert.Equal(new[] { 7, 9 }, rig.SheetRows);
                Assert.Equal("Error: " + problem.Message, rig.Editor.Rows[0].Cells["Length"].ErrorText);
            }, rows: zones, attach: false);
        }

        [Fact]
        public void TableView_Filter_HiddenRowKeepsItsWaitingEdit()
        {
            With(rig =>
            {
                TableEditorRow b1 = rig.Editor.EditorRows[1];
                rig.Fail(WriteOutcome.Busy);
                rig.Type(1, "Length", "9");
                Assert.Single(rig.Edits.Pending);

                // The filter hides the row while its edit still waits for Excel.
                rig.ShowOnly("A");
                Assert.Equal(new[] { 6, 8 }, rig.SheetRows);
                Assert.Same(b1, rig.Editor.FindRow(b1.Key));

                rig.View.ShowOnly(null);

                // Shown again, it is the same row, not one read anew: it holds what was sent, and shows it as waiting.
                Assert.Same(b1, rig.Editor.EditorRows[1]);
                Assert.Equal(N(9), b1["Length"]);
                Assert.Equal(N(9), (CellValue)rig.Editor.Rows[1].Cells["Length"].Value);
                Assert.True(rig.Waiting(1, "Length"));

                // Excel writes it: the wait ends, and the read shows the sheet.
                Assert.Equal(0, rig.Edits.RetryPending());
                Assert.Equal(N(9), rig.Stored.Rows.Single(r => r.SheetRow == 7)["Length"]);
                Assert.False(rig.Waiting(1, "Length"));
                Application.DoEvents();
                Assert.Same(b1, rig.Editor.EditorRows[1]);
                Assert.Equal(N(9), (CellValue)rig.Editor.Rows[1].Cells["Length"].Value);
                Assert.False(rig.Waiting(1, "Length"));
            });

            // Written while the row is still hidden: its wait ends there, and shown again it waits for nothing.
            With(rig =>
            {
                TableEditorRow b1 = rig.Editor.EditorRows[1];
                rig.Fail(WriteOutcome.Busy);
                rig.Type(1, "Length", "9");
                rig.ShowOnly("A");

                Assert.Equal(0, rig.Edits.RetryPending());
                Assert.Equal(N(9), rig.Stored.Rows.Single(r => r.SheetRow == 7)["Length"]);
                Assert.Equal(new[] { 6, 8 }, rig.SheetRows);
                // The read that follows the write is bound while the row is still hidden.
                Application.DoEvents();

                rig.View.ShowOnly(null);
                Assert.Same(b1, rig.Editor.EditorRows[1]);
                Assert.Equal(N(9), (CellValue)rig.Editor.Rows[1].Cells["Length"].Value);
                Assert.False(rig.Waiting(1, "Length"));
            });
        }

        [Fact]
        public void TableView_Filter_RefusalOnHiddenRow_ListedAbove()
        {
            With(rig =>
            {
                TableEditorRow b1 = rig.Editor.EditorRows[1];
                rig.Fail(WriteOutcome.Busy);
                rig.Type(1, "Length", "9");
                rig.ShowOnly("A");
                Assert.Same(b1, rig.Editor.FindRow(b1.Key));

                // Excel refuses it while the row is hidden: the row takes Excel's value back and keeps the words, which are said.
                rig.Fail(WriteOutcome.Conflict);
                Assert.Equal(0, rig.Edits.RetryPending());
                Assert.Equal(N(200), b1["Length"]);
                Assert.Equal("Error: " + Refused, rig.Editor.LastAnnouncement);
                Application.DoEvents();

                // The refusal is the table's own while the row is hidden, with the row's key: on no cell and in no row header.
                Assert.Equal(new[] { 6, 8 }, rig.SheetRows);
                TableProblem refusal = Assert.Single(rig.Editor.TableProblems);
                Assert.Equal("B / 1", TableReading.DisplayKey(refusal.Key));
                Assert.Equal(7, refusal.SheetRow);
                Assert.Equal("Length", refusal.Header);
                Assert.Equal(Refused, refusal.Message);
                Assert.Equal("Error: " + Refused, rig.Editor.Words.Prefixed(refusal));
                Assert.All(rig.Cells, c => Assert.Equal(string.Empty, c.ErrorText));
                Assert.All(rig.Editor.Rows.Cast<DataGridViewRow>(), r => Assert.Equal(string.Empty, r.Cells[0].ErrorText));

                rig.View.ShowOnly(null);

                // Shown again, the refusal is on its cell, as it would have been, and no longer the table's.
                Assert.Same(b1, rig.Editor.EditorRows[1]);
                Assert.Equal(N(200), (CellValue)rig.Editor.Rows[1].Cells["Length"].Value);
                Assert.Equal("Error: " + Refused, rig.Editor.Rows[1].Cells["Length"].ErrorText);
                Assert.False(rig.Waiting(1, "Length"));
                Assert.Empty(rig.Editor.TableProblems);
            });
        }

        [Fact]
        public void TableView_Filter_AnswerForHiddenRow_IsKept()
        {
            With(rig =>
            {
                TableEditorRow b1 = rig.Editor.EditorRows[1], b2 = rig.Editor.EditorRows[3];
                string b1Key = b1.Key, b2Key = b2.Key;
                rig.ShowOnly("A");
                Assert.Same(b1, rig.Editor.FindRow(b1Key));
                Assert.Same(b2, rig.Editor.FindRow(b2Key));

                // What is answered for a hidden row reaches the row itself: nothing is thrown, and the grid is as it was.
                Assert.True(rig.Editor.SetPending(b1, "Length", true));
                Assert.True(rig.Editor.ShowConflict(b1, "Length", N(200), "Changed in Excel."));
                Assert.Equal(N(200), b1["Length"]);
                Assert.True(rig.Editor.SetRowPending(b1, RowPending.Deleted));
                Assert.Equal(RowPending.Deleted, b1.Pending);
                Assert.True(rig.Editor.ShowRefusedDelete(b1, "The row is locked."));
                Assert.Equal(RowPending.None, b1.Pending);
                Assert.Equal(new[] { 6, 8 }, rig.SheetRows);

                rig.View.ShowOnly(null);

                // Shown again, the row carries what it was told: each refusal where it would have stood, and no wait left.
                Assert.Same(b1, rig.Editor.EditorRows[1]);
                Assert.Equal("Row error: The row is locked.", rig.Editor.Rows[1].Cells[0].ErrorText);
                Assert.Equal("Error: Changed in Excel.", rig.Editor.Rows[1].Cells["Length"].ErrorText);
                Assert.Equal(N(200), (CellValue)rig.Editor.Rows[1].Cells["Length"].Value);
                Assert.False(rig.Waiting(1, "Length"));
                Assert.Empty(rig.Editor.TableProblems);

                // Hidden again, both refusals are the table's own, each with the row's key and its own words.
                rig.ShowOnly("A");
                TableProblem[] listed = rig.Editor.TableProblems.ToArray();
                Assert.Equal(2, listed.Length);
                Assert.All(listed, p =>
                {
                    Assert.Equal("B / 1", TableReading.DisplayKey(p.Key));
                    Assert.Equal(7, p.SheetRow);
                    Assert.False(p.IsWarning);
                });
                Assert.Contains(listed, p => p.Header == "Length" && p.Message == "Changed in Excel.");
                Assert.Contains(listed, p => p.Header == null && p.Message == "The row is locked.");

                // Excel deletes a hidden row, as it deletes a shown one: it leaves the editor, with what stood on it.
                Assert.True(rig.Editor.EndRowDeleted(b1));
                Assert.Null(rig.Editor.FindRow(b1Key));
                Assert.Empty(rig.Editor.TableProblems);
                Assert.True(rig.Editor.SetRowPending(b2, RowPending.Deleted));
                Assert.True(rig.Editor.EndRowPending(b2, 0));
                Assert.Null(rig.Editor.FindRow(b2Key));
                Assert.Equal(new[] { 6, 8 }, rig.SheetRows);

                // A late answer for a row the editor no longer holds changes nothing.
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
            });
        }

        [Fact]
        public void TableView_Filter_RecordShowsTheFirstRowShown()
        {
            With(rig =>
            {
                TableProblem problem = Assert.Single(rig.Edits.Current.Tables[Zones.TableId].Problems);
                Assert.Equal(6, problem.SheetRow);
                DataGridView record = rig.View.Record.Grids[0];

                // The whole table: the record shows the read's first row, (A, 1), whose Length carries the problem.
                Assert.Equal(rig.Editor.Shown(T("x"), null), Value(record, ZoneLength));
                Assert.NotNull(record.Rows[ZoneLength].Tag);

                rig.ShowOnly("B");

                // The record shows the first row the filter accepted, (B, 1): its value, and none of the hidden row's problem.
                Assert.Equal(7, rig.Editor.EditorRows[0].SheetRow);
                Assert.Equal(rig.Editor.Shown(N(200), null), Value(record, ZoneLength));
                Assert.Null(record.Rows[ZoneLength].Tag);
                // The problem is still said above the sections, as one of another row is.
                Assert.Equal("Error: " + problem.Message, rig.View.Record.ProblemsLabel.Text);

                // No row accepted: the record is blank, and no problem colours a value.
                rig.ShowOnly("C");
                Assert.Equal(string.Empty, Value(record, ZoneType));
                Assert.Equal(string.Empty, Value(record, ZoneLength));
                Assert.Null(record.Rows[ZoneLength].Tag);
                Assert.Equal("Error: " + problem.Message, rig.View.Record.ProblemsLabel.Text);
            }, rows: ZoneWithProblem, attach: false, record: ZoneRecord);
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
            NewRowRead seen = null;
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
                // The page was given the table as the service last read it, before the row went in, and no row placed.
                Assert.Equal(Zones.TableId, seen.Table.TableId);
                Assert.Equal(4, seen.Table.BodyRowCount);
                Assert.Equal(4, seen.Table.Rows.Count);
                Assert.Empty(seen.Placed);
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
            }, fill: read =>
            {
                seen = read;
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

        // The fill is given the rows already placed (NewRowRead.Placed)

        /// <summary>The keys of the zones as a fill that numbers them leaves the table: A / 3 and A / 4 after A / 2, before B / 2.</summary>
        private static readonly string[] WithTwoMoreA =
            { "A / 1", "B / 1", "A / 2", "A / 3", "A / 4", "B / 2" };

        private static CellValue[] Numbers(IEnumerable<IReadOnlyDictionary<string, CellValue>> inserts) => inserts.Select(i => i["No."]).ToArray();

        [Fact]
        public void NewRowFill_BothRowsOfAPaste_SeeTheOnesBefore()
        {
            var reads = new List<NewRowRead>();
            With(rig =>
            {
                rig.ShowOnly("A");
                Assert.Equal(new[] { 6, 8 }, rig.SheetRows);
                // The second row shown's Length, then two lines past the last row: two rows the window adds.
                rig.Editor.CurrentCell = rig.Editor.Rows[1].Cells["Length"];
                rig.Fail(WriteOutcome.Busy);
                Assert.True(rig.Editor.PasteText("301\r\n50\r\n60"));

                // One batch: the whole paste waits together.
                Assert.Single(rig.Edits.Pending);
                Assert.Equal(0, rig.Edits.RetryPending());

                // The write's busy try, then the one that went through: one cell, of the row the paste started on.
                CellWrite set = Assert.Single(rig.Store.Writes.Last());
                Assert.Equal(2, rig.Store.Writes.Count);
                Assert.Equal("A / 2", TableReading.DisplayKey(set.Row.Key));
                Assert.Equal(8, set.Row.SheetRow);
                Assert.Equal(N(301), set.Value);
                // The second new row saw the first, in the same gesture: the values it was sent with and its place.
                Assert.Empty(reads[0].Placed);
                NewRowPlaced first = Assert.Single(reads[1].Placed);
                Assert.Equal(T("A"), first.Values["Type"]);
                Assert.Equal(N(3), first.Values["No."]);
                Assert.Equal(N(50), first.Values["Length"]);
                Assert.Equal(3, first.Position);
                // So each has its own number, and the paste is not refused.
                Assert.Equal(new[] { 3 }, rig.Store.Positions);
                Assert.Equal(new[] { N(3), N(4) }, Numbers(rig.Store.Inserts));
                Assert.Equal(new[] { N(50), N(60) }, rig.Store.Inserts.Select(i => i["Length"]));
                Assert.Equal(N(301), rig.Stored.Rows.Single(r => r.SheetRow == 8)["Length"]);
                Assert.Equal(WithTwoMoreA, rig.Keys);
                Assert.All(rig.Cells, c => Assert.Equal(string.Empty, c.ErrorText));
            }, fill: read =>
            {
                reads.Add(read);
                return NextA(read);
            });
        }

        [Fact]
        public void NewRowFill_WrittenRowDeletedInExcel_IsNoLongerPlaced()
        {
            // #1346 gate, architecture SHOULD-1 (PROBE_PlacedLeak): a written insert whose row Excel deletes before the next
            // fill must not stay placed, or the next zone is numbered past one the table no longer holds.
            var reads = new List<NewRowRead>();
            With(rig =>
            {
                // Written at once: A / 3 lands below the last A.
                rig.View.AddRow();
                rig.Type(4, "Length", "50");
                Application.DoEvents();
                Assert.Contains("A / 3", rig.Keys);

                // Excel deletes A / 3 and B / 2 by hand, and the table is read again.
                RowSnapshot a3 = rig.Stored.Rows.Single(r => TableReading.DisplayKey(r.Key) == "A / 3");
                RowSnapshot b2 = rig.Stored.Rows.Single(r => TableReading.DisplayKey(r.Key) == "B / 2");
                rig.Store.Inner.DeleteRows(Zones, new[] { new RowRef(b2.Key, b2.SheetRow), new RowRef(a3.Key, a3.SheetRow) });
                rig.Edits.Reload();
                Application.DoEvents();
                Assert.Equal(new[] { "A / 1", "B / 1", "A / 2" }, rig.Keys);

                rig.View.AddRow();
                rig.Type(rig.Editor.EditorRows.Count - 1, "Length", "60");
                Application.DoEvents();
                Assert.Empty(reads[1].Placed);
                Assert.Equal(N(3), rig.Store.Inserts.Last()["No."]);
                Assert.Equal(new[] { "A / 1", "B / 1", "A / 2", "A / 3" }, rig.Keys);
            }, fill: read =>
            {
                reads.Add(read);
                return NextA(read);
            });
        }

        [Fact]
        public void NewRowFill_RowAddedWhileAnInsertWaits_SeesTheWaitingOne()
        {
            var reads = new List<NewRowRead>();
            With(rig =>
            {
                rig.ShowOnly("A");
                // Excel is busy for the first insert, and again when the second row's gesture retries it: both wait.
                rig.Fail(WriteOutcome.Busy, 2);
                rig.View.AddRow();
                rig.Type(2, "Length", "50");
                rig.View.AddRow();
                rig.Type(3, "Length", "60");
                Assert.Equal(2, rig.Edits.Pending.Count);

                Assert.Equal(0, rig.Edits.RetryPending());

                // The second row saw the first, sent and still waiting: its own number, so it is not refused.
                NewRowPlaced first = Assert.Single(reads[1].Placed);
                Assert.Equal(N(3), first.Values["No."]);
                Assert.Equal(3, first.Position);
                Assert.Equal(new[] { N(3), N(3), N(3), N(4) }, Numbers(rig.Store.Inserts));
                Assert.Equal(new[] { "A / 3", "A / 4" }, rig.Editor.EditorRows.Skip(2).Select(r => TableReading.DisplayKey(r.Key)));
                Assert.All(rig.Cells, c => Assert.Equal(string.Empty, c.ErrorText));
                // Each was sent to the place after the last A of the read: the service writes the waiting one first and
                // moves the second below it.
                Assert.Equal(new[] { 3, 3, 3, 4 }, rig.Store.Positions);
                Assert.Equal(WithTwoMoreA, rig.Keys);

                // The read holds both now, so neither is placed any more: the next row takes its number and place from it.
                rig.View.AddRow();
                rig.Type(4, "Length", "70");
                Assert.Empty(reads[2].Placed);
                Assert.Equal(N(5), rig.Store.Inserts.Last()["No."]);
                Assert.Equal(5, rig.Store.Positions.Last());
                Assert.Equal(new[] { "A / 1", "B / 1", "A / 2", "A / 3", "A / 4", "A / 5", "B / 2" }, rig.Keys);
            }, fill: read =>
            {
                reads.Add(read);
                return NextA(read);
            });
        }

        [Fact]
        public void NewRowFill_AnInsertExcelDoesNotHold_IsNotPlaced()
        {
            var reads = new List<NewRowRead>();
            // Refused while it waits: the row is the window's again, and the next row takes the number it did not get.
            With(rig =>
            {
                rig.Fail(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(4, "Length", "50");
                Assert.Single(rig.Store.Inserts);

                rig.Fail(WriteOutcome.Conflict);
                Assert.Equal(0, rig.Edits.RetryPending());
                Assert.Contains(rig.Editor.Rows[4].Cells.Cast<DataGridViewCell>(), c => c.ErrorText.StartsWith("Error: ", StringComparison.Ordinal));

                rig.View.AddRow();
                rig.Type(5, "Length", "60");
                Assert.Empty(reads[1].Placed);
                // The two tries of the first row, then the second row: numbered as the first never was, and placed after A / 2.
                Assert.Equal(new[] { N(3), N(3), N(3) }, Numbers(rig.Store.Inserts));
                Assert.Equal(new[] { "A / 1", "B / 1", "A / 2", "A / 3", "B / 2" }, rig.Keys);
                Assert.Equal(N(60), rig.Stored.Rows[3]["Length"]);
            }, fill: read =>
            {
                reads.Add(read);
                return NextA(read);
            });

            // A store that fails: the batch is dropped, and the row is the window's again, to be sent once more.
            With(rig =>
            {
                rig.View.AddRow();
                rig.Store.ThrowNext = true;
                Assert.ThrowsAny<Exception>(() => rig.Type(4, "Length", "50"));

                rig.View.AddRow();
                rig.Type(5, "Length", "60");
                Assert.Empty(reads[1].Placed);
                Assert.Equal(new[] { N(3) }, Numbers(rig.Store.Inserts));
                Assert.Equal("A / 3", TableReading.DisplayKey(rig.Stored.Rows[3].Key));
            }, fill: read =>
            {
                reads.Add(read);
                return NextA(read);
            });

            // Written, then deleted by the user while its insert waited: gone from Excel once its delete is written.
            With(rig =>
            {
                rig.Fail(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(4, "Length", "50");
                Assert.True(rig.Editor.PrepareMenu(4));
                rig.Editor.RowMenu.Items[0].PerformClick();
                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();
                Assert.Equal(new[] { "A / 1", "B / 1", "A / 2", "B / 2" }, rig.Keys);

                rig.View.AddRow();
                rig.Type(4, "Length", "60");
                Assert.Empty(reads[1].Placed);
                Assert.Equal(N(3), rig.Store.Inserts.Last()["No."]);
            }, fill: read =>
            {
                reads.Add(read);
                return NextA(read);
            });
        }

        [Fact]
        public void NewRowFill_RowTheReadHoldsUnderItsKey_IsNoLongerPlaced()
        {
            var reads = new List<NewRowRead>();
            With(rig =>
            {
                rig.Fail(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(4, "Length", "50");
                Assert.Single(rig.Store.Inserts);

                // The same zone is typed by hand in Excel while the window's insert waits, and the table is read again.
                rig.Store.Inner.InsertRows(Zones, 3, new[] { Filled() });
                rig.Edits.Reload();

                // The read holds a row under that key, as the editor finds the window's row again: nothing is placed.
                rig.View.AddRow();
                rig.Type(5, "Length", "60");
                Assert.Empty(reads[1].Placed);
                // The waiting insert is refused as the duplicate it now is; the new row follows the row Excel holds.
                Assert.Contains(rig.Editor.Rows[4].Cells.Cast<DataGridViewCell>(), c => c.ErrorText.StartsWith("Error: ", StringComparison.Ordinal));
                Assert.Equal(N(4), rig.Store.Inserts.Last()["No."]);
                Assert.Equal(WithTwoMoreA, rig.Keys);
            }, fill: read =>
            {
                reads.Add(read);
                return NextA(read);
            });
        }

        [Fact]
        public void NewRowFill_HeaderNotAsTheSchemaSpellsIt_SetsNothingLater()
        {
            // The page keys its fill " type ", not as the schema spells the column.
            With(rig =>
            {
                rig.View.AddRow();
                TableEditorRow added = rig.Editor.EditorRows[4];

                rig.Type(4, "Length", "50");

                // The row and the insert hold it under the schema's own header.
                Assert.Equal(T("A"), added["Type"]);
                IReadOnlyDictionary<string, CellValue> insert = Assert.Single(rig.Store.Inserts);
                Assert.Equal(3, insert.Count);
                Assert.Equal(T("A"), insert["Type"]);
                Assert.Equal(N(3), insert["NO."]);
                Assert.Equal(1, rig.Calls);

                // Once the insert is written, nothing more is set: the row holds what was sent under the same header.
                Application.DoEvents();
                Assert.Equal(1, rig.Calls);
                Assert.Empty(rig.Store.Writes);
                RowSnapshot row = rig.Stored.Rows[2];
                Assert.Equal(T("A"), row["Type"]);
                Assert.Equal(N(3), row["No."]);
                Assert.Equal(N(50), row["Length"]);
            }, fill: read => new NewRowFill(new Dictionary<string, CellValue> { [" type "] = T("A"), ["No."] = N(3) }, 2));
        }

        [Fact]
        public void NewRowFill_DerivedCellAndTooltips_FollowTheFilledValuesAtOnce()
        {
            With(rig =>
            {
                rig.View.AddDerived(new DerivedColumn("Kind", "Length", rows => rows.Select(r => r["Type"]).ToList()));
                rig.View.AddRow();

                rig.Type(4, "Length", "50");

                // Before any read: the row's derived cell and the words of its × follow the filled Type, as they do a typed one.
                Assert.Equal(T("A"), (CellValue)rig.Editor.Rows[4].Cells["Kind"].Value);
                Assert.Equal(rig.Editor.Words.DeleteRow + " A / 3", rig.Editor.Rows[4].Cells[rig.Editor.DeleteColumn.Index].ToolTipText);
            }, fill: read => new NewRowFill(Filled(), 2));
        }

        // ---------------------------------------------------------------------------------------------------------------

        // What a record's value cell shows.
        private static string Value(DataGridView record, int row) => record.Rows[row].Cells[TableRecord.ValueName].Value as string;

        /// <summary>
        /// The zones (the four unless <paramref name="rows"/> says otherwise) in an in-memory store, read by a service, in a
        /// window table that is never shown: bound unless <paramref name="bound"/> is false, and attached to the service
        /// unless <paramref name="attach"/> is false, with the page's <paramref name="fill"/> where one is given, and shown
        /// as the record <paramref name="record"/> where one is given. The handles are made, so a post runs at the next DoEvents.
        /// </summary>
        private static void With(Action<Rig> act, CellValue[][] rows = null, bool attach = true, bool bound = true,
                                 Func<NewRowRead, NewRowFill> fill = null, IReadOnlyList<RecordSection> record = null)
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
                    if (record != null)
                    {
                        table.ShowAsRecord(record);
                        foreach (DataGridView grid in table.Record.Grids) { IntPtr madeToo = grid.Handle; }
                    }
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
