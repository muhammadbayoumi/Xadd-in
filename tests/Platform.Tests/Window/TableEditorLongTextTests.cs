using System;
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
    /// A table that holds a text wider than Windows lets a column be, 65,536 pixels, opens (#1731): the longest an Excel cell
    /// takes is 32,767 characters. No window is shown: a form's handle is made, and nothing is drawn on screen.
    /// </summary>
    public class TableEditorLongTextTests
    {
        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Type", ColumnType.Text, false),
        }, new TableSheetLayout("Piles"));

        [Theory]
        [InlineData("Pile", false)]        // the key is subject to the viewport limit even at Excel's maximum length
        [InlineData("Type", false)]        // any other fills the grid, and takes it as its least width
        [InlineData("Pile", true)]         // a mark on the cell widens its column by the glyph's room
        [InlineData("Type", true)]
        public void Excel_length_text_opens_within_the_key_or_scrolling_column_limit(string column, bool marked)
        {
            CellValue text = CellValue.FromText(new string('W', 32767)), other = CellValue.FromText("A-01");
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, Piles.Columns.Select(c => c.Header).ToArray(),
                new[] { Piles.Columns.Select(c => c.Header == column ? text : other).ToArray() });
            Sta.Run(() =>
            {
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 400) })
                using (var editor = new TableEditor(Piles, TableEditorColours.From(PackRegistry.ClayLight)) { Dock = DockStyle.Fill })
                {
                    form.Controls.Add(editor);
                    IntPtr unused = form.Handle, grid = editor.Handle;
                    editor.Bind(store.Read(Piles).Snapshot);
                    if (marked)
                    {
                        EntityRef cell = TableEntities.Cell("piles", column == "Pile" ? text.Text : "A-01", column);
                        editor.ShowFindings(new[] { new Finding("Z-01", Severity.Error, "Too long.", null, null, new[] { cell }, null, null) });
                        Assert.Equal("Error: Too long.", editor.Rows[0].Cells[column].ErrorText);
                        editor.Bind(store.Read(Piles).Snapshot);
                    }

                    Assert.Equal(column == "Pile" ? editor.ClientSize.Width * 3 / 10 : 65536, editor.Columns[column].Width);
                    Assert.Equal(text, editor.Rows[0].Cells[column].Value);
                    Assert.InRange(editor.Columns[column == "Pile" ? "Type" : "Pile"].Width, 40, 900);
                }
            });
        }
    }
}
