using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// A module's findings on the grid (#870 part 4): the cells, rows and column headers they name are marked, the marks of a
    /// set that is gone go, and marks that meet on a place are joined. No window is shown: a form's handle is made, and
    /// nothing is drawn on screen.
    /// </summary>
    public class TableEditorFindingsTests
    {
        private const string Id = "piles";

        private static readonly TableSchema Piles = new TableSchema(Id, "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Type", ColumnType.Text, false),
            new ColumnSpec("Bar", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        private static CellValue T(string s) => CellValue.FromText(s);

        private static CellValue N(double d) => CellValue.FromNumber(d);

        private static TableSnapshot Read(params CellValue[][] rows)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, Piles.Columns.Select(c => c.Header).ToArray(), rows);
            return store.Read(Piles).Snapshot;
        }

        private static TableSnapshot ThreePiles(CellValue a02Bar = default(CellValue)) => Read(
            new[] { T("A-01"), T("P1"), N(16) },
            new[] { T("A-02"), T("P2"), a02Bar.Kind == CellKind.Empty ? N(20) : a02Bar },
            new[] { T("A-03"), T("P1"), N(25) });

        private static Finding F(string rule, Severity severity, string title, params EntityRef[] subjects) =>
            new Finding(rule, severity, title, null, null, subjects, null, null);

        // A read whose sheet lacks the optional column Type: a warning on its header.
        private static TableSnapshot WithoutType()
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, new[] { "Pile", "Bar" },
                new[] { new[] { T("A-01"), N(16) }, new[] { T("A-02"), N(20) } });
            return store.Read(Piles).Snapshot;
        }

        private static EntityRef Cell(string key, string header) => TableEntities.Cell(Id, key, header);

        private static void With(Action<Editor> act, TableSnapshot read = null, Action<Editor> beforeBind = null)
        {
            Sta.Run(() =>
            {
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 400) })
                using (var editor = new Editor())
                {
                    form.Controls.Add(editor);
                    IntPtr unused = form.Handle;
                    beforeBind?.Invoke(editor);
                    editor.Bind(read ?? ThreePiles());
                    act(editor);
                }
            });
        }

        private sealed class Editor : TableEditor
        {
            public Editor() : base(Piles, TableEditorColours.From(PackRegistry.ClayLight))
            {
                Dock = DockStyle.Fill;
            }

            public TableEditorRow At(string key) => FindRow(key);

            public DataGridViewRow Row(string key) => Rows[EditorRows.ToList().IndexOf(FindRow(key))];

            public string Mark(string key, string column) => Row(key).Cells[column].ErrorText;

            public string Header(string column) => Columns[column].HeaderCell.ErrorText;
        }

        [Fact]
        public void CellRowAndColumn_MarkExactlyThose_AndAGoneFindingsMarkGoes()
        {
            With(editor =>
            {
                Finding cell = F("Z-01", Severity.Error, "Bar too small.", Cell("A-01", "Bar"));
                Finding row = F("Z-02", Severity.Warning, "No zones.", TableEntities.Row(Id, "A-02"));
                Finding column = F("Z-03", Severity.Warning, "Mixed bars.", TableEntities.Column(Id, "Bar"));
                editor.ShowFindings(new[] { cell, row, column });

                Assert.Equal("Error: Bar too small.", editor.Mark("A-01", "Bar"));
                // The cell's own stays on it; the row's stands on the row's first cell (#1698).
                Assert.Equal(string.Empty, editor.Row("A-01").Cells[0].ErrorText);
                Assert.Equal("Row warning: No zones.", editor.Row("A-02").Cells[0].ErrorText);
                Assert.Equal("Warning: Mixed bars.", editor.Header("Bar"));
                // Nothing else.
                Assert.Equal(string.Empty, editor.Mark("A-01", "Type"));
                Assert.Equal(string.Empty, editor.Mark("A-02", "Bar"));
                Assert.Equal(string.Empty, editor.Row("A-03").Cells[0].ErrorText);
                Assert.Equal(string.Empty, editor.Header("Type"));

                // The next set lacks the cell's and the column's: their marks go, the row's stays.
                editor.ShowFindings(new[] { row });
                Assert.Equal(string.Empty, editor.Mark("A-01", "Bar"));
                Assert.Equal(string.Empty, editor.Row("A-01").Cells[0].ErrorText);
                Assert.Equal(string.Empty, editor.Header("Bar"));
                Assert.Equal("Row warning: No zones.", editor.Row("A-02").Cells[0].ErrorText);

                editor.ShowFindings(new Finding[0]);
                Assert.Equal(string.Empty, editor.Row("A-02").Cells[0].ErrorText);
            });
        }

        [Fact]
        public void OtherTablesWholeTableAndInfo_MarkNothing()
        {
            With(editor =>
            {
                editor.ShowFindings(new[]
                {
                    F("Z-01", Severity.Error, "Elsewhere.", TableEntities.Cell("caps", "A-01", "Bar")),
                    F("Z-02", Severity.Error, "The whole table.", TableEntities.Table(Id)),
                    F("Z-03", Severity.Info, "Only a note.", Cell("A-01", "Bar")),
                    F("Z-04", Severity.Error, "No such row.", Cell("A-09", "Bar")),
                    F("Z-05", Severity.Error, "No such column.", Cell("A-01", "Depth")),
                });

                foreach (string key in new[] { "A-01", "A-02", "A-03" })
                {
                    Assert.Equal(string.Empty, editor.Row(key).Cells[0].ErrorText);
                    foreach (string column in new[] { "Pile", "Type", "Bar" }) Assert.Equal(string.Empty, editor.Mark(key, column));
                }
                Assert.Equal(string.Empty, editor.Header("Bar"));
            });
        }

        [Fact]
        public void TwoOnOneCell_TheGravestWins_AndBothAreListed()
        {
            With(editor =>
            {
                editor.ShowFindings(new[]
                {
                    F("Z-01", Severity.Warning, "Bar unusual.", Cell("A-01", "Bar")),
                    F("Z-02", Severity.Error, "Bar too small.", Cell("A-01", "Bar")),
                    F("Z-02", Severity.Error, "Bar too small.", Cell("A-01", "Bar")),
                });

                Assert.Equal("Error: Bar unusual.\nBar too small.", editor.Mark("A-01", "Bar"));
            });
        }

        [Fact]
        public void ReadProblemAndModuleFinding_OnOneCell_AreJoined_AndTheSameMessageIsListedOnce()
        {
            With(editor =>
            {
                string read = editor.Mark("A-02", "Bar");
                Assert.StartsWith("Error: ", read);
                string message = read.Substring("Error: ".Length);

                // Stage 1's copy of the read's problem, and a module's warning on the same cell.
                editor.ShowFindings(new[]
                {
                    F("T-01", Severity.Error, message, Cell("A-02", "Bar")),
                    F("Z-01", Severity.Warning, "Bar unusual.", Cell("A-02", "Bar")),
                });

                Assert.Equal("Error: " + message + "\nBar unusual.", editor.Mark("A-02", "Bar"));

                // The module's set goes; the read's problem stays.
                editor.ShowFindings(new Finding[0]);
                Assert.Equal(read, editor.Mark("A-02", "Bar"));
            }, read: ThreePiles(T("abc")));
        }

        [Fact]
        public void ARead_KeepsTheSetOnTheRowsItKeeps_ByKey()
        {
            With(editor =>
            {
                editor.ShowFindings(new[]
                {
                    F("Z-01", Severity.Error, "Bar too small.", Cell("A-03", "Bar")),
                    F("Z-02", Severity.Warning, "No zones.", TableEntities.Row(Id, "A-01")),
                });

                // A-01 gone, A-03 moved up: the marks follow the keys.
                editor.Bind(Read(new[] { T("A-03"), T("P1"), N(25) }, new[] { T("A-02"), T("P2"), N(20) }));

                Assert.Equal("Error: Bar too small.", editor.Mark("A-03", "Bar"));
                Assert.Equal(string.Empty, editor.Mark("A-02", "Bar"));
                Assert.Equal(string.Empty, editor.Row("A-02").Cells[0].ErrorText);
            });
        }

        [Fact]
        public void AKeyIsMatchedIgnoringCase_AndEveryRowOfTheKeyIsMarked()
        {
            With(editor =>
            {
                editor.ShowFindings(new[] { F("Z-01", Severity.Error, "No key.", TableEntities.Row(Id, "")) });

                // On the first cell, the row's own comes before the cell's.
                Assert.StartsWith("Row error: No key.\nError: 'Pile' is empty", editor.Rows[0].Cells[0].ErrorText);
                Assert.StartsWith("Row error: No key.\nError: 'Pile' is empty", editor.Rows[1].Cells[0].ErrorText);
                Assert.Equal(string.Empty, editor.Row("A-03").Cells[0].ErrorText);

                editor.ShowFindings(new[] { F("Z-02", Severity.Error, "Bar too small.", Cell("a-03", "bar")) });
                Assert.Equal("Error: Bar too small.", editor.Mark("A-03", "Bar"));
            }, read: Read(
                new[] { T(""), T("P1"), N(16) },
                new[] { T(""), T("P2"), N(20) },
                new[] { T("A-03"), T("P1"), N(25) }));
        }

        [Fact]
        public void AnOffListWarning_GivesWayToAModuleFinding()
        {
            With(editor =>
            {
                Assert.Equal("Warning: P9 is not a pile type.", editor.Mark("A-01", "Type"));

                editor.ShowFindings(new[] { F("Z-01", Severity.Error, "Type unknown.", Cell("A-01", "Type")) });
                Assert.Equal("Error: Type unknown.", editor.Mark("A-01", "Type"));

                editor.ShowFindings(new Finding[0]);
                Assert.Equal("Warning: P9 is not a pile type.", editor.Mark("A-01", "Type"));
            }, read: Read(new[] { T("A-01"), T("P9"), N(16) }),
               beforeBind: editor => editor.SetList("Type", new[] { "P1", "P2" }, v => v + " is not a pile type."));
        }

        [Fact]
        public void ExcelsAnswer_ShowsFirst_OnACellAndOnARow()
        {
            // #1484's gate, tests SHOULD-1: an answer from Excel is the cell's or the row's newest word, before any finding.
            With(editor =>
            {
                editor.ShowFindings(new[]
                {
                    F("Z-01", Severity.Warning, "Bar unusual.", Cell("A-01", "Bar")),
                    F("Z-02", Severity.Warning, "No zones.", TableEntities.Row(Id, "A-02")),
                });
                TableEditorRow a01 = editor.At("A-01");
                editor.SetPending(a01, "Bar", true);
                Assert.True(editor.ShowConflict(a01, "Bar", N(8), "Changed in Excel."));
                TableEditorRow a02 = editor.At("A-02");
                editor.SetRowPending(a02, RowPending.Deleted);
                Assert.True(editor.ShowRefusedDelete(a02, "The row is locked."));

                Assert.Equal("Error: Changed in Excel.", editor.Mark("A-01", "Bar"));
                Assert.Equal("Row error: The row is locked.", editor.Row("A-02").Cells[0].ErrorText);
            });
        }

        /// <summary>One mistake shows one sign (#1887): a cell's finding names its row too, as <see cref="TableFindings"/> makes it.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ACellsFinding_ThatNamesItsRowToo_StandsOnTheRowOnlyWhereItsCellIsNotSeen(bool seen)
        {
            With(editor =>
            {
                editor.Columns["Bar"].Visible = seen;
                editor.ShowFindings(new[] { F("Z-01", Severity.Error, "Bar is empty.", Cell("A-01", "Bar"), TableEntities.Row(Id, "A-01")) });

                Assert.Equal(seen ? string.Empty : "Row error: Bar is empty.", editor.Row("A-01").Cells[0].ErrorText);
                Assert.Equal("Error: Bar is empty.", editor.Mark("A-01", "Bar"));
                // The row keeps its edge, 2 px at its start, with a sign of its own or without one; the current row's bar has 3.
                Padding room = editor.RingRoomOf(editor.Row("A-01").Cells.Cast<DataGridViewCell>().First(c => c.Visible));
                Assert.Equal(2, room.Left - room.Right);

                // Another finding on the row as a whole keeps its own sign there.
                editor.ShowFindings(new[]
                {
                    F("Z-01", Severity.Error, "Bar is empty.", Cell("A-01", "Bar"), TableEntities.Row(Id, "A-01")),
                    F("Z-02", Severity.Warning, "No zones.", TableEntities.Row(Id, "A-01")),
                });
                Assert.Equal(seen ? "Row warning: No zones." : "Row error: Bar is empty.\nNo zones.", editor.Row("A-01").Cells[0].ErrorText);
            });
        }

        [Fact]
        public void ARowsReadProblem_AndAModuleFinding_AreJoined()
        {
            // #1484's gate, tests SHOULD-2: the row's join, as the cell's.
            With(editor =>
            {
                editor.SetFinding(editor.At("A-03"), null, Severity.Warning, "Read oddly.");
                editor.ShowFindings(new[] { F("Z-01", Severity.Error, "No zones.", TableEntities.Row(Id, "A-03")) });

                Assert.Equal("Row error: Read oddly.\nNo zones.", editor.Row("A-03").Cells[0].ErrorText);
            });
        }

        [Fact]
        public void AHeadersReadProblem_AndAModuleFinding_AreJoined_AndTheReadsStaysWhenTheSetGoes()
        {
            // #1484's gate, tests SHOULD-2: the header's join; the read's own column problem stays under a module's.
            With(editor =>
            {
                string read = editor.Header("Type");
                Assert.StartsWith("Warning: ", read);

                editor.ShowFindings(new[] { F("Z-01", Severity.Error, "Types unknown.", TableEntities.Column(Id, "Type")) });
                Assert.Equal("Error: " + read.Substring("Warning: ".Length) + "\nTypes unknown.", editor.Header("Type"));

                editor.ShowFindings(new Finding[0]);
                Assert.Equal(read, editor.Header("Type"));
            }, read: WithoutType());
        }

        [Fact]
        public void AHeadersReadWarning_AndAModuleWarning_StayAWarning()
        {
            // #1495's gate, tests SHOULD-1: the join takes the graver of the two marks, so a read's warning joined with a
            // module's warning stays a warning. The mark's severity and its words come from TableFindings.SeverityOf in two
            // places (#1074), and only this join shows the severity apart from the words.
            With(editor =>
            {
                string read = editor.Header("Type");
                Assert.StartsWith("Warning: ", read);

                editor.ShowFindings(new[] { F("Z-01", Severity.Warning, "Types unknown.", TableEntities.Column(Id, "Type")) });
                Assert.Equal(read + "\nTypes unknown.", editor.Header("Type"));
            }, read: WithoutType());
        }

        [Fact]
        public void ClearFindings_KeepsTheModulesSet()
        {
            // #1484's gate, tests SHOULD-3: ClearFindings is the read's; only the module's next set replaces its marks.
            With(editor =>
            {
                editor.ShowFindings(new[]
                {
                    F("Z-01", Severity.Error, "Bar too small.", Cell("A-01", "Bar")),
                    F("Z-02", Severity.Warning, "No zones.", TableEntities.Row(Id, "A-02")),
                    F("Z-03", Severity.Warning, "Mixed bars.", TableEntities.Column(Id, "Bar")),
                });

                editor.ClearFindings();

                Assert.Equal("Error: Bar too small.", editor.Mark("A-01", "Bar"));
                Assert.Equal("Row warning: No zones.", editor.Row("A-02").Cells[0].ErrorText);
                Assert.Equal("Warning: Mixed bars.", editor.Header("Bar"));
            });
        }

        [Fact]
        public void ShowFindings_Refusals()
        {
            With(editor =>
            {
                Assert.Throws<ArgumentNullException>(() => editor.ShowFindings(null));
                Assert.Throws<ArgumentException>(() => editor.ShowFindings(new Finding[] { null }));
            });
        }
    }
}
