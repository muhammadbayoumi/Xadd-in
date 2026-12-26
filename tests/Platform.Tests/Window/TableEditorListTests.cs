using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.window;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// A column made a list column at runtime (#1301 part c): its items, a pick sent as a typed value, and the off-list mark.
    /// No window is shown: a form's handle is made, and nothing is drawn on screen.
    /// </summary>
    public class TableEditorListTests
    {
        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Type", ColumnType.Text, false),
            new ColumnSpec("Bar", ColumnType.Number, false),
            new ColumnSpec("Kind", ColumnType.Choice, false, choices: new[] { "Bored", "Driven" }),
        }, new TableSheetLayout("Piles"));

        private static CellValue T(string s) => CellValue.FromText(s);

        private static CellValue N(double d) => CellValue.FromNumber(d);

        private static TableSnapshot Read(params CellValue[][] rows)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, Piles.Columns.Select(c => c.Header).ToArray(), rows);
            return store.Read(Piles).Snapshot;
        }

        private static TableSnapshot PilesRead(string a01Type = "P1", double a01Bar = 16) => Read(
            new[] { T("A-01"), T(a01Type), N(a01Bar), T("Bored") },
            new[] { T("A-02"), T("P2"), N(20), T("Driven") });

        private static readonly Func<string, string> NotAType = v => v + " is not a pile type.";

        /// <summary>An editor in a form whose handle is made, never shown, on an STA thread for the combo box's editor.</summary>
        private static void With(Action<Editor> act, Action<Editor> beforeBind = null, TableSnapshot read = null)
        {
            Sta.Run(() =>
            {
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 400) })
                using (var editor = new Editor())
                {
                    form.Controls.Add(editor);
                    IntPtr unused = form.Handle;
                    beforeBind?.Invoke(editor);
                    editor.Bind(read ?? PilesRead());
                    act(editor);
                    Assert.Empty(editor.DataErrors);
                }
            });
        }

        private sealed class Editor : TableEditor
        {
            public Editor() : base(Piles, TableEditorColours.From(PackRegistry.ClayLight))
            {
                Dock = DockStyle.Fill;
                DataError += (s, e) =>
                {
                    DataErrors.Add(e.Exception);
                    e.ThrowException = false;
                };
                CellEdited += (s, e) => Edited.Add(e);
            }

            public List<Exception> DataErrors { get; } = new List<Exception>();
            public List<CellEditedEventArgs> Edited { get; } = new List<CellEditedEventArgs>();

            public DataGridViewCell Cell(string key, string column) => Rows[EditorRows.ToList().IndexOf(FindRow(key))].Cells[column];

        }

        private static string[] Items(Editor editor, string column) =>
            ((DataGridViewComboBoxColumn)editor.Columns[column]).Items.Cast<string>().ToArray();

        [Fact]
        public void SetList_MakesAComboColumn()
        {
            int display = -1;
            With(editor =>
            {
                var type = Assert.IsType<DataGridViewComboBoxColumn>(editor.Columns["Type"]);
                // At the same place, with the same name and header.
                Assert.Equal(1, type.Index);
                Assert.Equal(display, type.DisplayIndex);
                Assert.Equal("Type", type.Name);
                Assert.Equal("Type", type.HeaderText);
                Assert.Equal(new[] { "P1", "P2" }, Items(editor, "Type"));
                // The value read shows in it as it is.
                Assert.Equal("P1", editor.Cell("A-01", "Type").FormattedValue);
                // A column without a list stays a text column.
                Assert.IsNotType<DataGridViewComboBoxColumn>(editor.Columns["Bar"]);
            }, e =>
            {
                display = e.Columns["Type"].DisplayIndex;
                int width = e.Columns["Type"].Width = 133;
                e.Columns["Type"].ReadOnly = true;
                e.SetList("Type", new[] { "P1", "P2" }, NotAType);
                Assert.Equal(width, e.Columns["Type"].Width);
                Assert.True(e.Columns["Type"].ReadOnly);
            });
        }

        [Fact]
        public void SetList_ReplacesItems_DedupesIgnoringCase()
        {
            With(editor =>
            {
                DataGridViewColumn column = editor.Columns["Type"];
                editor.SetList("Type", new[] { "P3", "p3", "P1", "P3 " }, NotAType);
                // The same column, its items replaced; a repeat ignoring case is kept once, at its first place.
                Assert.Same(column, editor.Columns["Type"]);
                Assert.Equal(new[] { "P3", "P1", "P3 " }, Items(editor, "Type"));
            }, e => e.SetList("Type", new[] { "P1", "P2" }, NotAType));
        }

        [Fact]
        public void SetList_AfterBind_FirstTimeThrows()
        {
            With(editor =>
            {
                Assert.Throws<InvalidOperationException>(() => editor.SetList("Type", new[] { "P1" }, NotAType));
                Assert.IsNotType<DataGridViewComboBoxColumn>(editor.Columns["Type"]);
            });
        }

        [Fact]
        public void SetList_Refusals()
        {
            With(editor => { }, e =>
            {
                Assert.Throws<ArgumentNullException>(() => e.SetList(null, new[] { "P1" }, NotAType));
                Assert.Throws<ArgumentNullException>(() => e.SetList("Type", null, NotAType));
                Assert.Throws<ArgumentNullException>(() => e.SetList("Type", new[] { "P1" }, null));
                Assert.Throws<ArgumentNullException>(() => e.SetList("Type", new[] { "P1", null }, NotAType));
                Assert.Throws<ArgumentException>(() => e.SetList("Easting", new[] { "P1" }, NotAType));
                Assert.Throws<ArgumentException>(() => e.SetList("Kind", new[] { "Bored" }, NotAType));
                e.AddDerived(new DerivedColumn("From", "Bar", rows => rows.Select(r => CellValue.Empty).ToList()));
                Assert.Throws<ArgumentException>(() => e.SetList("From", new[] { "1" }, NotAType));
                // Nothing refused became a list column.
                Assert.IsNotType<DataGridViewComboBoxColumn>(e.Columns["Type"]);
            });
        }

        // Types into the current cell's box as a user does: the box's text changes and says so (#1718).
        private static void TypeInBox(Editor editor, string key, string column, string text)
        {
            editor.CurrentCell = editor.Cell(key, column);
            Assert.True(editor.BeginEdit(true));
            var box = Assert.IsAssignableFrom<ComboBox>(editor.EditingControl);
            box.Text = text;
            editor.NotifyCurrentCellDirty(true);
        }

        [Fact]
        public void ChoiceCell_TypedValueItLacks_IsRefusedWithTheWords()
        {
            // #1718: Windows' fixed list put a choice of its own in the value's place. The schema's choices are all the column
            // takes, so the cell keeps the text open and says so.
            With(editor =>
            {
                TypeInBox(editor, "A-01", "Kind", "Jacked");
                Assert.Throws<InvalidOperationException>(() => editor.CurrentCell = editor.Cell("A-01", "Type")); // it stays

                Assert.Same(editor.Cell("A-01", "Kind"), editor.CurrentCell);
                Assert.True(editor.IsCurrentCellInEditMode);
                Assert.Equal("Jacked", editor.EditingControl.Text);
                Assert.StartsWith("Error: 'Kind' must be one of Bored, Driven", editor.CurrentCell.ErrorText);
                Assert.Empty(editor.Edited);
            });
        }

        [Fact]
        public void ChoiceCell_TypedChoice_IsTaken()
        {
            With(editor =>
            {
                TypeInBox(editor, "A-01", "Kind", "Driven");
                editor.CurrentCell = editor.Cell("A-01", "Type");
                Assert.Equal(T("Driven"), Assert.Single(editor.Edited).After);
                Assert.Equal(string.Empty, editor.Cell("A-01", "Kind").ErrorText);
            });
        }

        [Fact]
        public void ListCell_OpensOnItsOwnValue_ListedOrNot_AndABlankOneEmpty()
        {
            With(editor =>
            {
                foreach (string key in new[] { "A-01", "A-02", "A-01" }) // one box serves every cell
                {
                    editor.CurrentCell = editor.Cell(key, "Type");
                    Assert.True(editor.BeginEdit(true));
                    Assert.Equal(key == "A-01" ? "P9" : string.Empty, editor.EditingControl.Text);
                    Assert.True(editor.EndEdit());
                }
                Assert.Empty(editor.Edited);
            }, e =>
               {
                   e.SetList("Type", new[] { "P1", "P2" }, NotAType);
                   e.SetFallback(new BlankFallback("Type", r => T("P1"), "The first type")); // shown in the blank cell, not in its box
               },
               Read(new[] { T("A-01"), T("P9"), N(16), T("Bored") }, new[] { T("A-02"), CellValue.Empty, N(20), T("Driven") }));
        }

        [Fact]
        public void ListCell_PickNumber_SendsNumber()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Cell("A-01", "Bar");
                Assert.True(editor.BeginEdit(false));
                var combo = Assert.IsAssignableFrom<ComboBox>(editor.EditingControl);
                combo.SelectedIndex = 2;
                editor.NotifyCurrentCellDirty(true);
                Assert.True(editor.EndEdit());

                CellEditedEventArgs edit = Assert.Single(editor.Edited);
                Assert.Equal("Bar", edit.Header);
                Assert.Equal(N(16), edit.Before);
                // "25" in a Number column is the number 25, as if typed.
                Assert.Equal(N(25), edit.After);
                Assert.Equal(string.Empty, editor.Cell("A-01", "Bar").ErrorText);
            }, e => e.SetList("Bar", new[] { "16", "20", "25" }, v => v + " is not a bar size."));
        }

        [Fact]
        public void ListCell_OffList_ShownAndMarkedWarning()
        {
            With(editor =>
            {
                DataGridViewCell cell = editor.Cell("A-01", "Type");
                Assert.Equal("P9", cell.FormattedValue);
                Assert.Equal("Warning: P9 is not a pile type.", cell.ErrorText);
                Assert.Equal(string.Empty, editor.Cell("A-02", "Type").ErrorText);
                // Spaces around a value are not counted, as a check matches a mark.
                Assert.Equal(string.Empty, editor.Cell("A-02", "Type").ErrorText);
                // A number matches by the text the cell shows.
                Assert.Equal(string.Empty, editor.Cell("A-02", "Bar").ErrorText);
                Assert.Equal("Warning: 16 is not a bar size.", editor.Cell("A-01", "Bar").ErrorText);
                // A warning stops nothing and is no table problem.
                Assert.Empty(editor.TableProblems);
            }, e =>
            {
                e.SetList("Type", new[] { "p1", "P2" }, NotAType);
                e.SetList("Bar", new[] { "20", "25" }, v => v + " is not a bar size.");
            }, Read(new[] { T("A-01"), T("P9"), N(16), T("Bored") }, new[] { T("A-02"), T(" P2 "), N(20), T("Driven") }));
        }

        [Fact]
        public void SetList_WhileItsListIsOpen_ClosesItFirst()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Cell("A-01", "Type");
                Assert.True(editor.BeginEdit(false));
                Assert.True(editor.IsCurrentCellInEditMode);

                editor.SetList("Type", new[] { "P1", "P2", "P3" }, NotAType);

                // The open drop-down is closed, so it never shows the old items; the new ones stand.
                Assert.False(editor.IsCurrentCellInEditMode);
                Assert.Null(editor.EditingControl);
                Assert.Equal(new[] { "P1", "P2", "P3" }, Items(editor, "Type"));
            }, e => e.SetList("Type", new[] { "P1", "P2" }, NotAType));
        }

        [Fact]
        public void ListCell_OffList_MarkClearsWhenListGainsIt()
        {
            With(editor =>
            {
                DataGridViewCell cell = editor.Cell("A-01", "Type");
                Assert.Equal("Warning: P9 is not a pile type.", cell.ErrorText);

                editor.SetList("Type", new[] { "P1", "P2", "p9" }, NotAType);
                Assert.Equal(string.Empty, cell.ErrorText);

                // And comes back when the list loses it again; a read that holds a listed value takes it away.
                editor.SetList("Type", new[] { "P1", "P2" }, NotAType);
                Assert.Equal("Warning: P9 is not a pile type.", editor.Cell("A-01", "Type").ErrorText);
                editor.Bind(PilesRead());
                Assert.Equal(string.Empty, editor.Cell("A-01", "Type").ErrorText);

                // A listed value picked over a marked one takes the mark away as it is sent.
                editor.Bind(PilesRead(a01Type: "P9"));
                Assert.Equal("Warning: P9 is not a pile type.", editor.Cell("A-01", "Type").ErrorText);
                editor.CurrentCell = editor.Cell("A-01", "Type");
                Assert.True(editor.BeginEdit(false));
                ((ComboBox)editor.EditingControl).SelectedIndex = 1;
                editor.NotifyCurrentCellDirty(true);
                Assert.True(editor.EndEdit());
                Assert.Equal(T("P2"), Assert.Single(editor.Edited).After);
                Assert.Equal(string.Empty, editor.Cell("A-01", "Type").ErrorText);
            }, e => e.SetList("Type", new[] { "P1", "P2" }, NotAType), PilesRead(a01Type: "P9"));
        }

        [Fact]
        public void ListCell_ReadErrorWinsOverMark()
        {
            TableSnapshot read = Read(
                new[] { T("A-01"), T("P1"), T("sixteen"), T("Bored") },
                new[] { T("A-02"), T("P2"), N(20), T("Driven") });
            With(editor =>
            {
                // "sixteen" is no number: the read's error stands on the cell, not the off-list warning.
                Assert.StartsWith("Error: ", editor.Cell("A-01", "Bar").ErrorText);
                editor.SetList("Bar", new[] { "20", "25" }, v => v + " is not a bar size.");
                Assert.StartsWith("Error: ", editor.Cell("A-01", "Bar").ErrorText);
                // A finding set on a marked cell takes its place.
                editor.Bind(PilesRead());
                Assert.StartsWith("Warning: 16 ", editor.Cell("A-01", "Bar").ErrorText);
                Assert.True(editor.SetFinding(editor.FindRow("A-01"), "Bar", mbi.platform.validation.Severity.Error, "Too thin."));
                Assert.Equal("Error: Too thin.", editor.Cell("A-01", "Bar").ErrorText);
                // ClearFindings takes the finding away, and the warning is worked out again.
                editor.ClearFindings();
                Assert.StartsWith("Warning: 16 ", editor.Cell("A-01", "Bar").ErrorText);
            }, e => e.SetList("Bar", new[] { "20", "25" }, v => v + " is not a bar size."), read);
        }

        [Fact]
        public void ListCell_EmptyList_MarksNothing()
        {
            With(editor =>
            {
                Assert.Equal(string.Empty, editor.Cell("A-01", "Type").ErrorText);
                Assert.Empty(Items(editor, "Type"));
                Assert.Equal("P9", editor.Cell("A-01", "Type").FormattedValue);
                // A list that gains items marks what it does not hold; emptied again, it marks nothing.
                editor.SetList("Type", new[] { "P1" }, NotAType);
                Assert.Equal("Warning: P9 is not a pile type.", editor.Cell("A-01", "Type").ErrorText);
                editor.SetList("Type", new string[0], NotAType);
                Assert.Equal(string.Empty, editor.Cell("A-01", "Type").ErrorText);
            }, e => e.SetList("Type", new string[0], NotAType), PilesRead(a01Type: "P9"));
        }
    }
}
