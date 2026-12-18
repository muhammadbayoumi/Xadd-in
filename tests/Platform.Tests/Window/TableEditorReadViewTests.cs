using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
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
    /// The TableEditor's read view (W-S7 part 1b, #147): its columns and the × after the key, a read shown and found again,
    /// numbers in the column's format, derived and italic values, a choice cell, the ×'s request and words, the skeleton,
    /// and the contrast-theme path. No window is shown: a form's handle is made, and nothing is drawn on screen.
    /// </summary>
    public class TableEditorReadViewTests
    {
        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Type", ColumnType.Choice, true, choices: new[] { "P1", "P2" }),
            new ColumnSpec("Easting", ColumnType.Number, true, numberFormat: "#,##0.00"),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        private static readonly TableSchema Settings = new TableSchema("settings", "Settings", new string[0], new[]
        {
            new ColumnSpec("Cover", ColumnType.Number, false),
        }, new TableSheetLayout("Settings"));

        private static CellValue T(string s) => CellValue.FromText(s);

        private static CellValue N(double d) => CellValue.FromNumber(d);

        private static TableSnapshot Read(TableSchema schema, params CellValue[][] rows)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), rows);
            return store.Read(schema).Snapshot;
        }

        private static TableSnapshot PilesRead() => Read(Piles,
            new[] { T("A-01"), T("P1"), N(512340.5), N(12) },
            new[] { T("A-02"), T("P9"), N(1234.5), CellValue.Empty },
            new[] { T("B-01"), T("P2"), N(7), N(14.25) });

        /// <summary>An editor in a form whose handle is made, never shown.</summary>
        private static void With(TableSchema schema, Action<TestEditor> act, bool contrast = false)
        {
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 400) })
            using (var editor = new TestEditor(schema, TableEditorColours.From(PackRegistry.ClayLight), contrast) { Dock = DockStyle.Fill })
            {
                editor.NumberFormat = new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };
                form.Controls.Add(editor);
                IntPtr unused = form.Handle;
                act(editor);
            }
        }

        private sealed class TestEditor : TableEditor
        {
            private readonly bool _contrast;

            public TestEditor(TableSchema schema, TableEditorColours colours, bool contrast) : base(schema, colours)
            {
                // The base constructor applies the colours before this field is set; apply them again on the contrast path.
                _contrast = contrast;
                Colours = colours;
            }

            protected override bool HighContrast => _contrast;

            public void Click(int column, int row) => OnCellContentClick(new DataGridViewCellEventArgs(column, row));

            public string Tip(int column, int row) => ToolTipOf(column, row);

            /// <summary>The style a cell is drawn in once the editor has formatted it.</summary>
            public DataGridViewCellStyle Style(int row, string column)
            {
                DataGridViewCell cell = Rows[row].Cells[column];
                return FormatCell(cell.ColumnIndex, row, cell.Value, new DataGridViewCellStyle(cell.InheritedStyle)).CellStyle;
            }

            public string Shows(int row, string column) => (string)Rows[row].Cells[column].FormattedValue;
        }

        private static List<string> OnScreen(TableEditor editor) =>
            editor.Columns.Cast<DataGridViewColumn>().OrderBy(c => c.DisplayIndex).Select(c => c.Name).ToList();

        [Fact]
        public void The_delete_column_stands_frozen_right_after_the_key()
        {
            With(Piles, editor =>
            {
                Assert.Equal(new[] { "Pile", "mbi.delete", "Type", "Easting", "Length" }, OnScreen(editor));
                Assert.True(editor.Columns["mbi.delete"].Frozen);
                Assert.True(editor.Columns["Pile"].Frozen);
                Assert.False(editor.Columns["Type"].Frozen);
                Assert.True(editor.RowHeadersVisible);
            });
        }

        [Fact]
        public void A_table_without_keys_keeps_its_delete_last_unfrozen_and_shows_no_row_header()
        {
            With(Settings, editor =>
            {
                Assert.Equal(new[] { "Cover", "mbi.delete" }, OnScreen(editor));
                Assert.False(editor.Columns["mbi.delete"].Frozen);
                Assert.False(editor.RowHeadersVisible);
            });
        }

        [Fact]
        public void A_derived_column_comes_right_after_its_column_and_the_delete_stays_after_the_key()
        {
            With(Piles, editor =>
            {
                editor.AddDerived(new DerivedColumn("From", "Easting", rows => rows.Select(r => N(1)).ToList()));
                editor.AddDerived(new DerivedColumn("To", "Easting", rows => rows.Select(r => N(2)).ToList()));
                Assert.Equal(new[] { "Pile", "mbi.delete", "Type", "Easting", "From", "To", "Length" }, OnScreen(editor));
                Assert.True(editor.Columns["From"].ReadOnly);
                Assert.Throws<ArgumentException>(() => editor.AddDerived(new DerivedColumn("Easting", "Pile", rows => new CellValue[rows.Count])));
                Assert.Throws<ArgumentException>(() => editor.AddDerived(new DerivedColumn("Toe", "Nothing", rows => new CellValue[rows.Count])));
            });
        }

        [Fact]
        public void A_read_shows_its_rows_in_order_and_takes_no_typing()
        {
            With(Piles, editor =>
            {
                editor.Bind(PilesRead());
                Assert.Equal(new[] { "A-01", "A-02", "B-01" }, editor.EditorRows.Select(r => r.Key));
                Assert.Same(editor.EditorRows[1], editor.FindRow("a-02"));
                Assert.Null(editor.FindRow("C-01"));
                Assert.True(editor.ReadOnly);
                Assert.False(editor.IsLoading);
            });
        }

        [Fact]
        public void A_read_of_another_table_is_refused()
        {
            With(Piles, editor => Assert.Throws<ArgumentException>(() => editor.Bind(Read(Settings, new[] { N(50) }))));
        }

        [Fact]
        public void Numbers_take_the_column_s_format_and_Excel_s_separators_right_aligned_and_text_left()
        {
            With(Piles, editor =>
            {
                editor.Bind(PilesRead());
                Assert.Equal("512.340,50", editor.Shows(0, "Easting"));
                Assert.Equal("14,25", editor.Shows(2, "Length"));
                Assert.Equal("", editor.Shows(1, "Length"));
                Assert.Equal(DataGridViewContentAlignment.MiddleRight, editor.Style(0, "Easting").Alignment);
                Assert.Equal(DataGridViewContentAlignment.MiddleLeft, editor.Style(0, "Pile").Alignment);
            });
        }

        [Fact]
        public void A_choice_cell_shows_a_value_that_is_no_choice_as_text()
        {
            With(Piles, editor =>
            {
                int errors = 0;
                editor.DataError += (s, e) => errors++;
                editor.Bind(PilesRead());
                Assert.Equal("P9", editor.Rows[1].Cells["Type"].FormattedValue);
                Assert.Equal("P2", editor.Rows[2].Cells["Type"].FormattedValue);
                Assert.Equal(0, errors);
            });
        }

        [Fact]
        public void A_derived_column_is_computed_from_the_rows_in_italics_with_its_words()
        {
            With(Piles, editor =>
            {
                editor.AddDerived(new DerivedColumn("Double", "Length",
                    rows => rows.Select(r => r["Length"].IsBlank ? CellValue.Empty : N(r["Length"].Number * 2)).ToList(),
                    "0.0", description: "Computed in the window"));
                editor.Bind(PilesRead());
                Assert.Equal("28,5", editor.Shows(2, "Double"));
                Assert.True(editor.Style(2, "Double").Font.Italic);
                Assert.False(editor.Style(2, "Length").Font.Italic);
                Assert.Equal("Computed in the window", editor.Tip(editor.Columns["Double"].Index, 2));
            });
        }

        [Fact]
        public void A_derived_column_that_gives_no_value_for_each_row_is_refused()
        {
            With(Piles, editor =>
            {
                editor.AddDerived(new DerivedColumn("Broken", "Length", rows => new CellValue[1]));
                Assert.Throws<InvalidOperationException>(() => editor.Bind(PilesRead()));
            });
        }

        [Fact]
        public void A_blank_cell_with_a_fallback_shows_it_in_italics_and_says_where_it_comes_from()
        {
            With(Piles, editor =>
            {
                editor.SetFallback(new BlankFallback("length", r => N(9), "From Preferences"));
                editor.Bind(PilesRead());
                int length = editor.Columns["Length"].Index;
                Assert.Equal("9", editor.Shows(1, "Length"));
                Assert.True(editor.Style(1, "Length").Font.Italic);
                Assert.Equal("From Preferences", editor.Tip(length, 1));
                Assert.Equal(CellValue.Empty, editor.EditorRows[1]["Length"]);
                Assert.Equal("12", editor.Shows(0, "Length"));
                Assert.False(editor.Style(0, "Length").Font.Italic);
                Assert.Null(editor.Tip(length, 0));
                Assert.Throws<ArgumentException>(() => editor.SetFallback(new BlankFallback("Toe", r => N(1), "words")));
            });
        }

        [Fact]
        public void The_delete_asks_for_its_row_and_names_it()
        {
            With(Piles, editor =>
            {
                editor.Bind(PilesRead());
                var asked = new List<TableEditorRow>();
                editor.DeleteRequested += (s, e) => asked.AddRange(e.Rows);
                int delete = editor.Columns["mbi.delete"].Index;
                editor.Click(delete, 1);
                editor.Click(editor.Columns["Pile"].Index, 0);
                Assert.Equal(new[] { editor.EditorRows[1] }, asked);
                Assert.Equal("Delete row A-02", editor.Tip(delete, 1));
            });
        }

        [Fact]
        public void A_table_of_one_row_keeps_its_row_and_says_why()
        {
            With(Settings, editor =>
            {
                editor.Bind(Read(Settings, new[] { N(50) }));
                editor.Words = new TableEditorWords { OneRowRule = "A settings table keeps its row." };
                bool asked = false;
                editor.DeleteRequested += (s, e) => asked = true;
                int delete = editor.Columns["mbi.delete"].Index;
                editor.Click(delete, 0);
                Assert.False(asked);
                Assert.Equal("A settings table keeps its row.", editor.Tip(delete, 0));
            });
        }

        [Fact]
        public void A_header_s_tip_is_its_column_s_description()
        {
            With(Piles, editor =>
            {
                editor.SetTip("easting", new ColumnTip("Easting", "The pile's easting, in metres."));
                Assert.Equal("The pile's easting, in metres.", editor.Columns["Easting"].ToolTipText);
                editor.SetTip("Easting", null);
                Assert.Equal("", editor.Columns["Easting"].ToolTipText);
                Assert.Throws<ArgumentException>(() => editor.SetTip("Toe", null));
            });
        }

        [Fact]
        public void A_read_keeps_the_current_cell_on_the_same_row_found_by_its_key()
        {
            With(Piles, editor =>
            {
                editor.Bind(PilesRead());
                editor.CurrentCell = editor.Rows[1].Cells["Easting"];
                editor.Bind(Read(Piles,
                    new[] { T("B-01"), T("P2"), N(7), N(14.25) },
                    new[] { T("A-01"), T("P1"), N(512340.5), N(12) },
                    new[] { T("A-02"), T("P1"), N(1234.5), CellValue.Empty }));
                Assert.Equal(2, editor.CurrentCell.RowIndex);
                Assert.Equal(editor.Columns["Easting"].Index, editor.CurrentCell.ColumnIndex);
            });
        }

        [Fact]
        public void A_read_keeps_a_row_with_a_blank_key_by_its_sheet_row()
        {
            With(Piles, editor =>
            {
                editor.Bind(Read(Piles,
                    new[] { T("A-01"), T("P1"), N(1), N(1) },
                    new[] { CellValue.Empty, T("P1"), N(2), N(2) },
                    new[] { T("A-03"), T("P1"), N(3), N(3) }));
                editor.CurrentCell = editor.Rows[1].Cells["Length"];
                editor.Bind(Read(Piles,
                    new[] { T("A-01"), T("P1"), N(1), N(1) },
                    new[] { CellValue.Empty, T("P1"), N(5), N(5) },
                    new[] { T("A-03"), T("P1"), N(3), N(3) }));
                Assert.Equal(1, editor.CurrentCell.RowIndex);
                Assert.Equal(editor.Columns["Length"].Index, editor.CurrentCell.ColumnIndex);
            });
        }

        [Fact]
        public void Loading_covers_the_grid_until_the_read_comes()
        {
            With(Piles, editor =>
            {
                editor.Bind(PilesRead());
                editor.BeginLoading();
                Assert.True(editor.IsLoading);
                Assert.Empty(editor.EditorRows);
                Assert.Equal(0, editor.Rows.Count);
                Assert.Equal(ScrollBars.None, editor.ScrollBars);
                editor.Bind(PilesRead());
                Assert.False(editor.IsLoading);
                Assert.Equal(ScrollBars.Both, editor.ScrollBars);
            });
        }

        [Fact]
        public void The_pack_s_colours_reach_the_grid_and_a_dark_pack_colours_the_headers()
        {
            With(Piles, editor =>
            {
                TableEditorColours light = editor.Colours;
                Assert.Equal(light.Background, editor.BackgroundColor);
                Assert.Equal(light.GridLine, editor.GridColor);
                Assert.Equal(light.Foreground, editor.DefaultCellStyle.ForeColor);
                Assert.True(editor.EnableHeadersVisualStyles);
                Assert.Equal(SystemColors.Highlight, editor.DefaultCellStyle.SelectionBackColor);

                TableEditorColours dark = TableEditorColours.From(PackRegistry.ClayDark);
                editor.Colours = dark;
                Assert.Equal(dark.Background, editor.BackgroundColor);
                Assert.False(editor.EnableHeadersVisualStyles);
                Assert.Equal(dark.HeaderBack.Value, editor.ColumnHeadersDefaultCellStyle.BackColor);
                Assert.Equal(dark.HeaderFore.Value, editor.ColumnHeadersDefaultCellStyle.ForeColor);
                Assert.Throws<ArgumentNullException>(() => editor.Colours = null);
            });
        }

        [Fact]
        public void A_contrast_theme_takes_Windows_own_colours()
        {
            With(Piles, editor =>
            {
                Assert.Equal(SystemColors.Window, editor.BackgroundColor);
                Assert.Equal(SystemColors.WindowText, editor.GridColor);
                Assert.Equal(SystemColors.WindowText, editor.DefaultCellStyle.ForeColor);
                Assert.Equal(SystemColors.Control, editor.ColumnHeadersDefaultCellStyle.BackColor);
                Assert.False(editor.EnableHeadersVisualStyles);
            }, contrast: true);
        }

        private sealed class FakeThemeApi : IControlThemeApi
        {
            public readonly List<KeyValuePair<IntPtr, bool>> Calls = new List<KeyValuePair<IntPtr, bool>>();

            public void SetDarkParts(IntPtr hwnd, bool dark) => Calls.Add(new KeyValuePair<IntPtr, bool>(hwnd, dark));
        }

        [Theory]
        [InlineData(false, false, false)]
        [InlineData(true, false, true)]
        [InlineData(true, true, false)]
        public void Windows_own_parts_go_dark_through_the_host_s_seam_in_a_dark_pack_only(bool darkPack, bool contrast, bool dark)
        {
            var api = new FakeThemeApi();
            using (var form = new Form { ShowInTaskbar = false })
            using (var editor = new TestEditor(Piles, TableEditorColours.From(PackRegistry.ClayLight), contrast) { ThemeApi = api })
            {
                form.Controls.Add(editor);
                IntPtr unused = form.Handle;
                api.Calls.Clear();
                editor.Colours = TableEditorColours.From(darkPack ? PackRegistry.ClayDark : PackRegistry.ClayLight);
                Assert.Contains(new KeyValuePair<IntPtr, bool>(editor.Handle, dark), api.Calls);
                Assert.All(api.Calls, c => Assert.Equal(dark, c.Value));
            }
        }

        [Fact]
        public void Rows_are_28_logical_pixels_high()
        {
            With(Piles, editor =>
            {
                editor.Bind(PilesRead());
                float scale;
                using (Graphics screen = Graphics.FromHwnd(editor.Handle)) scale = screen.DpiX / 96f;
                Assert.Equal((int)Math.Round(TableEditor.RowHeight * scale), editor.Rows[0].Height);
            });
        }
    }
}
