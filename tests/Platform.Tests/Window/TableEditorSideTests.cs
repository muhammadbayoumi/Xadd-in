using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// A column's side (<see cref="ColumnSpec.Side"/>; #1377, the coordinator's alignment piece, 2026-12-23). A table definition
    /// can set a column on the left or on the right, and the side decides the column's header, every one of its cells and its
    /// editor. A column left at <see cref="ColumnSide.ByKind"/> keeps today's rule: a number column's header on the right
    /// (record row 9), and each value where its kind puts it. No window is shown: the form's handle and the grid's are made,
    /// and nothing is drawn on screen.
    /// </summary>
    public class TableEditorSideTests
    {
        private const DataGridViewContentAlignment Left = DataGridViewContentAlignment.MiddleLeft;
        private const DataGridViewContentAlignment Right = DataGridViewContentAlignment.MiddleRight;
        private const DataGridViewContentAlignment Middle = DataGridViewContentAlignment.MiddleCenter;

        // One row for each kind a cell holds: a number, a text, TRUE or FALSE, and a blank.
        private static readonly string[] Keys = { "A-01", "A-02", "A-03", "A-04" };

        private static CellValue T(string s) => CellValue.FromText(s);

        private static CellValue N(double d) => CellValue.FromNumber(d);

        // Length holds numbers and Type text, so the side each is set to here is not the side their kind gives their values.
        private static TableSchema Piles(ColumnSide length, ColumnSide type) => new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Length", ColumnType.Number, false, unit: "mm", side: length),
            new ColumnSpec("Type", ColumnType.Text, false, side: type),
        }, new TableSheetLayout("Piles"));

        private static TableSnapshot Read(TableSchema schema)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), new[]
            {
                new[] { T("A-01"), N(12000), T("P1") },
                new[] { T("A-02"), T("long"), N(4) },
                new[] { T("A-03"), CellValue.FromBoolean(true), CellValue.FromBoolean(false) },
                new[] { T("A-04"), CellValue.Empty, CellValue.Empty },
            });
            return store.Read(schema).Snapshot;
        }

        /// <summary>
        /// An editor of <paramref name="schema"/>'s table, docked in a form on an STA thread, its handles made;
        /// <paramref name="beforeBind"/> runs before the read, where a column can become a list column (SetList).
        /// </summary>
        private static void With(TableSchema schema, Action<Editor> act, Action<Editor> beforeBind = null)
        {
            Sta.Run(() =>
            {
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 400) })
                using (var editor = new Editor(schema))
                {
                    form.Controls.Add(editor);
                    IntPtr unused = form.Handle;
                    IntPtr own = editor.Handle;
                    beforeBind?.Invoke(editor);
                    editor.Bind(Read(schema));
                    act(editor);
                    Assert.Empty(editor.DataErrors);
                }
            });
        }

        private sealed class Editor : TableEditor
        {
            public Editor(TableSchema schema) : base(schema, TableEditorColours.From(PackRegistry.ClayLight))
            {
                Dock = DockStyle.Fill;
                DataError += (s, e) =>
                {
                    DataErrors.Add(e.Exception);
                    e.ThrowException = false;
                };
            }

            public List<Exception> DataErrors { get; } = new List<Exception>();

            public DataGridViewCell Cell(string key, string column) => Rows[EditorRows.ToList().IndexOf(FindRow(key))].Cells[column];
        }

        private static DataGridViewContentAlignment Header(TableEditor editor, string column) =>
            editor.Columns[column].HeaderCell.InheritedStyle.Alignment;

        // Each row's value as the grid formats it: the side its cell is drawn on, which the record view takes too.
        private static IEnumerable<DataGridViewContentAlignment> Cells(Editor editor, string column) => Keys.Select(key =>
        {
            DataGridViewCell cell = editor.Cell(key, column);
            return editor.FormatCell(cell.ColumnIndex, cell.RowIndex, cell.Value, new DataGridViewCellStyle()).CellStyle.Alignment;
        }).ToList();

        // Where each row's editor lines its text up, opened on the cell and closed with nothing typed.
        private static IEnumerable<HorizontalAlignment> Editors(Editor editor, string column) => Keys.Select(key =>
        {
            editor.CurrentCell = editor.Cell(key, column);
            Assert.True(editor.BeginEdit(true));
            HorizontalAlignment side = ((TextBox)editor.EditingControl).TextAlign;
            editor.CancelEdit();
            editor.EndEdit();
            return side;
        }).ToList();

        [Fact]
        public void A_column_set_to_a_side_puts_its_header_every_cell_and_its_editor_there()
        {
            // By their kind, Length's header and its number stand on the right, TRUE in the middle, and a blank number's editor
            // on the right; Type's header, its text and its blank on the left, and FALSE in the middle. So each line fails on a
            // grid that ignores the side.
            With(Piles(ColumnSide.Left, ColumnSide.Right), editor =>
            {
                Assert.Equal(Left, Header(editor, "Length"));
                Assert.Equal(Right, Header(editor, "Type"));
                Assert.Equal(new[] { Left, Left, Left, Left }, Cells(editor, "Length"));
                Assert.Equal(new[] { Right, Right, Right, Right }, Cells(editor, "Type"));
                Assert.Equal(new[] { HorizontalAlignment.Left, HorizontalAlignment.Left, HorizontalAlignment.Left, HorizontalAlignment.Left },
                             Editors(editor, "Length"));
                Assert.Equal(new[] { HorizontalAlignment.Right, HorizontalAlignment.Right, HorizontalAlignment.Right, HorizontalAlignment.Right },
                             Editors(editor, "Type"));
            });
        }

        [Fact]
        public void A_list_column_keeps_the_side_its_table_sets()
        {
            // SetList makes a column a list column before the first read, and shows its header again. A list's editor is a
            // drop-down, which lines up no text, so its header and its cells are what the side decides.
            With(Piles(ColumnSide.Left, ColumnSide.Right), editor =>
            {
                Assert.IsType<DataGridViewComboBoxColumn>(editor.Columns["Length"]);
                Assert.IsType<DataGridViewComboBoxColumn>(editor.Columns["Type"]);
                Assert.Equal(Left, Header(editor, "Length"));
                Assert.Equal(Right, Header(editor, "Type"));
                Assert.Equal(new[] { Left, Left, Left, Left }, Cells(editor, "Length"));
                Assert.Equal(new[] { Right, Right, Right, Right }, Cells(editor, "Type"));
            }, beforeBind: e =>
            {
                e.SetList("Length", new[] { "12000", "15000" }, v => v + " is not a stock length.");
                e.SetList("Type", new[] { "P1", "P2" }, v => v + " is not a pile type.");
            });
        }

        [Fact]
        public void A_column_with_no_side_set_keeps_today_s_rule_by_its_kind()
        {
            Assert.Equal(ColumnSide.ByKind, new ColumnSpec("Length", ColumnType.Number, false).Side);
            With(Piles(ColumnSide.ByKind, ColumnSide.ByKind), editor =>
            {
                // A number column's header on the right (record row 9), a text column's on the left.
                Assert.Equal(Right, Header(editor, "Length"));
                Assert.Equal(Left, Header(editor, "Type"));
                // Each value where its kind puts it, in either column: a number on the right, a text and a blank on the left,
                // TRUE and FALSE in the middle, as Excel shows them.
                Assert.Equal(new[] { Right, Left, Middle, Left }, Cells(editor, "Length"));
                Assert.Equal(new[] { Left, Right, Middle, Left }, Cells(editor, "Type"));
                // The editor lines up as the cell shows the value, and a blank number column's on the right (#147 O3).
                Assert.Equal(new[] { HorizontalAlignment.Right, HorizontalAlignment.Left, HorizontalAlignment.Center, HorizontalAlignment.Right },
                             Editors(editor, "Length"));
                Assert.Equal(new[] { HorizontalAlignment.Left, HorizontalAlignment.Right, HorizontalAlignment.Center, HorizontalAlignment.Left },
                             Editors(editor, "Type"));
            });
        }
    }
}
