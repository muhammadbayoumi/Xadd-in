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
    /// The TableEditor's scrollbar corner (#914): in a dark pack the square where the grid's two scrollbars meet takes the
    /// pack's background; a light pack, a contrast theme or a grid with one scrollbar paints nothing new. No window is shown
    /// and nothing is drawn on screen: the grid's handle is made without a parent.
    /// </summary>
    public class TableEditorCornerTests
    {
        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Type", ColumnType.Choice, true, choices: new[] { "P1", "P2" }),
            new ColumnSpec("Easting", ColumnType.Number, true, numberFormat: "#,##0.00"),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        /// <summary>
        /// The least width given to one column, as a wide value gives it: wider than the narrow grid has room for, so its
        /// horizontal scrollbar shows. Its least width, not its width: the columns the grid scrolls fill its width, and Length,
        /// the last of them, takes the room the others leave, whatever width it is given (#1377 task 3, record row 13).
        /// </summary>
        private const int WideColumn = 600;

        /// <summary>Too narrow for the columns and too short for the rows: both scrollbars show.</summary>
        private static readonly Size Narrow = new Size(320, 200);

        /// <summary>Wide enough for every column, the wide one too: only the vertical scrollbar shows.</summary>
        private static readonly Size Wide = new Size(1200, 200);

        /// <summary>A read of 200 rows, taller than either grid here.</summary>
        private static TableSnapshot LongRead() => Read(200);

        /// <summary>
        /// A read of three rows, as the read view's own fixture shows. With the header row they take 112 px of the narrow
        /// grid's 200 (a row and the header row are 28 px each, <see cref="TableEditor.RowHeight"/>), so the grid needs no
        /// vertical scrollbar for them and keeps the room for its horizontal one.
        /// </summary>
        private static TableSnapshot ShortRead() => Read(3);

        /// <summary>A read of <paramref name="count"/> rows: row <c>i</c> is pile A-<c>i</c>.</summary>
        private static TableSnapshot Read(int count)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            CellValue[][] rows = Enumerable.Range(1, count).Select(i => new[]
            {
                CellValue.FromText("A-" + i), CellValue.FromText("P1"), CellValue.FromNumber(512340.5), CellValue.FromNumber(i),
            }).ToArray();
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, Piles.Columns.Select(c => c.Header).ToArray(), rows);
            return store.Read(Piles).Snapshot;
        }

        /// <summary>
        /// An editor over <paramref name="read"/>, in <paramref name="colours"/> and of <paramref name="size"/>, with its
        /// wide column. Its handle is made and it is never shown: it has no parent, so WinForms parks its handle in its hidden
        /// parking window, nothing reaches the screen, and the grid lays its scrollbars out as a shown one does. A form whose
        /// handle is made and which is never shown, as the other TableEditor tests use, would not do: every part of it reads as
        /// not visible, and the grid shows no scrollbar at all. A cell's data error is recorded and fails the test (#898).
        /// </summary>
        private static void With(TableEditorColours colours, Size size, TableSnapshot read, Action<Editor> act)
        {
            using (var editor = new Editor(Piles, colours) { Size = size })
            {
                IntPtr own = editor.Handle;
                editor.Bind(read);
                // As the editor widens a column: out of the fill, so Windows takes no other column's room for it.
                DataGridViewColumn wide = editor.Columns["Length"];
                wide.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                wide.MinimumWidth = WideColumn;
                wide.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                act(editor);
                Assert.Empty(editor.DataErrors);
            }
        }

        /// <summary>The scrollbars the grid shows: the rows overflow both grids, the columns the narrow one only.</summary>
        private static void Shows(Editor editor, bool horizontal)
        {
            Assert.True(editor.Vertical.Visible, "The grid shows its vertical scrollbar.");
            Assert.Equal(horizontal, editor.Horizontal.Visible);
        }

        private sealed class Editor : TableEditor
        {
            public Editor(TableSchema schema, TableEditorColours colours) : base(schema, colours)
            {
                DataError += (s, e) =>
                {
                    DataErrors.Add(e.Exception);
                    e.ThrowException = false;
                };
            }

            /// <summary>The data errors the grid raised; any one fails the test.</summary>
            public List<Exception> DataErrors { get; } = new List<Exception>();

            /// <summary>The grid's own vertical scrollbar, where the grid laid it out.</summary>
            public ScrollBar Vertical => VerticalScrollBar;

            /// <summary>The grid's own horizontal scrollbar, where the grid laid it out.</summary>
            public ScrollBar Horizontal => HorizontalScrollBar;
        }

        [Fact]
        public void In_a_dark_pack_the_scrollbar_corner_takes_the_pack_s_background()
        {
            // #914: the square between the two scrollbars is the grid's own, and Windows drew it light in the dark pack too.
            With(TableEditorColours.From(PackRegistry.ClayDark), Narrow, LongRead(), editor =>
            {
                Shows(editor, horizontal: true);
                Rectangle corner = editor.ScrollCorner();
                Assert.False(corner.IsEmpty);
                Assert.Equal(new Rectangle(editor.Vertical.Left, editor.Horizontal.Top, editor.Vertical.Width, editor.Horizontal.Height), corner);
                using (var picture = new Bitmap(editor.Width, editor.Height))
                {
                    editor.DrawToBitmap(picture, new Rectangle(Point.Empty, editor.Size));
                    Color atCentre = picture.GetPixel(corner.Left + corner.Width / 2, corner.Top + corner.Height / 2);
                    Assert.Equal(editor.Colours.Background.ToArgb(), atCentre.ToArgb());
                }
            });
        }

        [Fact]
        public void In_a_light_pack_the_corner_is_left_to_Windows()
        {
            With(TableEditorColours.From(PackRegistry.ClayLight), Narrow, LongRead(), editor =>
            {
                Shows(editor, horizontal: true);
                Assert.Equal(Rectangle.Empty, editor.ScrollCorner());
            });
        }

        [Fact]
        public void Under_a_contrast_theme_the_corner_is_left_to_Windows()
        {
            With(TableEditorColours.Contrast(), Narrow, LongRead(), editor =>
            {
                Shows(editor, horizontal: true);
                Assert.Equal(Rectangle.Empty, editor.ScrollCorner());
            });
        }

        [Fact]
        public void With_one_scrollbar_there_is_no_corner()
        {
            With(TableEditorColours.From(PackRegistry.ClayDark), Wide, LongRead(), editor =>
            {
                Shows(editor, horizontal: false);
                Assert.Equal(Rectangle.Empty, editor.ScrollCorner());
            });
        }

        [Fact]
        public void With_only_the_horizontal_scrollbar_there_is_no_corner()
        {
            // #914: the one-scrollbar grid the test above leaves out. Three rows fit, so the grid hides its vertical scrollbar;
            // the wide column does not, so it shows the horizontal one. With one scrollbar there is no square between two: a
            // rule that asked for the horizontal scrollbar alone would still fill a square at the hidden vertical scrollbar's
            // place.
            With(TableEditorColours.From(PackRegistry.ClayDark), Narrow, ShortRead(), editor =>
            {
                Assert.False(editor.Vertical.Visible, "The grid shows no vertical scrollbar: its three rows fit.");
                Assert.True(editor.Horizontal.Visible, "The grid shows its horizontal scrollbar.");
                Assert.Equal(Rectangle.Empty, editor.ScrollCorner());
            });
        }
    }
}
