using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.pages;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The grid's headers and widths (#1377 task 3; record rows 8, 9 and 13). A column's unit stands in its header after its
    /// words, "Length (mm)", in the window only: it comes from <see cref="ColumnSpec.Unit"/> or <see cref="DerivedColumn.Unit"/>,
    /// and a copy gives the words alone, as Excel's own headers hold them. A number column's header stands on the right, over
    /// its values. The columns fill the grid's width, none narrower than its header or its widest value, and the key and the ×
    /// keep their width. No window is shown: the form's handle and the grid's are made, and nothing is drawn on screen.
    /// </summary>
    // Table rows that were copied are remembered once for the whole process, so the classes that copy take turns (#2515).
    [Collection("Copies table rows")]
    public class TableEditorHeaderTests
    {
        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Length", ColumnType.Number, false, unit: "mm"),
            new ColumnSpec("Count", ColumnType.Integer, false),
            new ColumnSpec("Type", ColumnType.Text, false),
            new ColumnSpec("Bar", ColumnType.Number, false, unit: "mm"),
            new ColumnSpec("Kind", ColumnType.Choice, false, choices: new[] { "Bored", "Driven" }),
        }, new TableSheetLayout("Piles"));

        // The columns the grid scrolls, which fill its width. Pile is the key, which stays in view.
        private static readonly string[] Scrolled = { "Length", "Count", "Type", "Bar", "Kind" };

        // Every table column's least width, whatever its header and values (TableEditor's TextColumn and ChoiceColumn).
        private const int Floor = 40;

        private static CellValue T(string s) => CellValue.FromText(s);

        private static CellValue N(double d) => CellValue.FromNumber(d);

        private static TableSnapshot Read(params CellValue[][] rows)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, Piles.Columns.Select(c => c.Header).ToArray(), rows);
            return store.Read(Piles).Snapshot;
        }

        private static TableSnapshot PilesRead() => Read(
            new[] { T("A-01"), N(12000), N(4), T("P1"), N(16), T("Bored") },
            new[] { T("A-02"), N(14500), N(6), T("P2"), N(20), T("Driven") });

        // A-01's type is the widest value of its column, so a glyph beside it needs more than the column's least width. On
        // Count the header is wider than the values and leaves the glyph its room (#1665's gate, the tests' review).
        private static TableSnapshot WideTypeRead() => Read(
            new[] { T("A-01"), N(12000), N(4), T("Precast square 450"), N(16), T("Bored") },
            new[] { T("A-02"), N(14500), N(6), T("P2"), N(20), T("Driven") });

        private static DerivedColumn Span() =>
            new DerivedColumn("Span", "Length", rows => rows.Select(r => N(500)).ToList(), numeric: true, unit: "mm");

        /// <summary>
        /// An editor docked in a form <paramref name="width"/> px wide, on an STA thread for the combo box's editor. The form's
        /// handle and the grid's are made and the form is never shown, so the grid lays its columns out as a shown one does.
        /// </summary>
        private static void With(Action<Form, Editor> act, Action<Editor> beforeBind = null, int width = 900, TableSnapshot read = null)
        {
            Sta.Run(() =>
            {
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(width, 400) })
                using (var editor = new Editor())
                {
                    form.Controls.Add(editor);
                    IntPtr unused = form.Handle;
                    IntPtr own = editor.Handle;
                    beforeBind?.Invoke(editor);
                    editor.Bind(read ?? PilesRead());
                    act(form, editor);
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
            }

            public List<Exception> DataErrors { get; } = new List<Exception>();

            public DataGridViewCell Cell(string key, string column) => Rows[EditorRows.ToList().IndexOf(FindRow(key))].Cells[column];
        }

        private static DataGridViewContentAlignment HeaderAlignment(TableEditor editor, string column) =>
            editor.Columns[column].HeaderCell.InheritedStyle.Alignment;

        // The width the grid's columns take, its row headers' included.
        private static int Taken(TableEditor editor) =>
            editor.Columns.GetColumnsWidth(DataGridViewElementStates.Visible) + (editor.RowHeadersVisible ? editor.RowHeadersWidth : 0);

        // The least width a column of the table takes: its header's and its widest value's, and never under the floor.
        private static int Least(DataGridViewColumn column) =>
            Math.Max(Floor, column.GetPreferredWidth(DataGridViewAutoSizeColumnMode.AllCells, true));

        // The columns end at the grid's right edge, and none is narrower than its header or its widest value.
        private static void Fills(TableEditor editor)
        {
            Assert.Equal(editor.ClientSize.Width, Taken(editor));
            Whole(editor);
        }

        // The scrolled columns share the room the key and the × leave, in proportion to what each needs, as the
        // approved mock (#1377 stage 4, round 2) and concept v26 do.
        private static void Shares(TableEditor editor)
        {
            int room = editor.ClientSize.Width - editor.Columns["Pile"].Width - editor.DeleteColumn.Width;
            int needs = Scrolled.Sum(c => Least(editor.Columns[c]));
            foreach (string name in Scrolled)
            {
                double share = (double)room * Least(editor.Columns[name]) / needs;
                Assert.InRange(editor.Columns[name].Width, share - 1, share + 1);
            }
        }

        private static void Whole(TableEditor editor)
        {
            foreach (DataGridViewColumn column in editor.Columns)
            {
                if (column == editor.DeleteColumn) continue;
                Assert.True(column.Width >= Least(column), $"{column.Name} is {column.Width} px; its header and values take {Least(column)}.");
            }
        }

        private static string TextOf(object data) =>
            data as string ?? (data is MemoryStream stream ? Encoding.UTF8.GetString(stream.ToArray()) : string.Empty);

        // Each column's name, its place among the columns and its place on screen.
        private static List<string> Places(TableEditor editor) =>
            editor.Columns.Cast<DataGridViewColumn>().Select(c => c.Name + "@" + c.Index + "/" + c.DisplayIndex).ToList();

        [Theory]
        [InlineData(".")]
        [InlineData(" ")]
        public void One_cell_copies_the_row_digits(string group)
        {
            With((form, editor) =>
            {
                editor.NumberFormat = new System.Globalization.NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = group };
                editor.CurrentCell = editor.Rows[0].Cells["Length"];
                Assert.Equal("1" + group + "234,123456789", editor.CurrentCell.FormattedValue);
                string cell = editor.GetClipboardContent().GetText();
                editor.Rows[0].Selected = true;
                string field = editor.GetClipboardContent().GetText().Split('\t')[1];
                Assert.Equal("1234,12345678901", field);
                Assert.Equal(field, cell);
            }, read: Read(new[] { T("A"), N(1234.12345678901), N(4), T("P1"), N(16), T("Bored") }));
        }

        [Fact]
        public void A_unit_stands_after_the_header_s_words_and_the_column_keeps_its_name()
        {
            With((form, editor) =>
            {
                Assert.Equal("Length (mm)", editor.Columns["Length"].HeaderText);
                Assert.Equal("Length", editor.Columns["Length"].Name);
                Assert.Equal("Bar (mm)", editor.Columns["Bar"].HeaderText);
                // A column with no unit shows its words alone.
                Assert.Equal("Pile", editor.Columns["Pile"].HeaderText);
                Assert.Equal("Count", editor.Columns["Count"].HeaderText);
                Assert.Equal("Kind", editor.Columns["Kind"].HeaderText);
                // A screen reader reads the header as it is shown, unit included, and each cell by it.
                Assert.Equal("Length (mm)", editor.Columns["Length"].HeaderCell.AccessibilityObject.Name);
                Assert.Equal("Length (mm), A-01", editor.Cell("A-01", "Length").AccessibilityObject.Name);
            });
        }

        [Fact]
        public void A_derived_column_shows_its_own_unit_and_a_numeric_one_its_header_on_the_right()
        {
            With((form, editor) =>
            {
                Assert.Equal("Span (mm)", editor.Columns["Span"].HeaderText);
                Assert.Equal("Span", editor.Columns["Span"].Name);
                Assert.Equal(DataGridViewContentAlignment.MiddleRight, HeaderAlignment(editor, "Span"));
                Assert.Equal("Note", editor.Columns["Note"].HeaderText);
                Assert.Equal(DataGridViewContentAlignment.MiddleLeft, HeaderAlignment(editor, "Note"));
            }, e =>
            {
                e.AddDerived(Span());
                e.AddDerived(new DerivedColumn("Note", "Type", rows => rows.Select(r => T("n")).ToList()));
            });
        }

        [Fact]
        public void A_number_column_s_header_stands_on_the_right_over_its_values_in_every_pack()
        {
            With((form, editor) =>
            {
                foreach (TableEditorColours colours in new[]
                         {
                             TableEditorColours.From(PackRegistry.ClayDark), TableEditorColours.Contrast(), TableEditorColours.From(PackRegistry.ClayLight),
                         })
                {
                    editor.Colours = colours;
                    Assert.Equal(DataGridViewContentAlignment.MiddleRight, HeaderAlignment(editor, "Length"));
                    Assert.Equal(DataGridViewContentAlignment.MiddleRight, HeaderAlignment(editor, "Count"));
                    Assert.Equal(DataGridViewContentAlignment.MiddleLeft, HeaderAlignment(editor, "Pile"));
                    Assert.Equal(DataGridViewContentAlignment.MiddleLeft, HeaderAlignment(editor, "Type"));
                    Assert.Equal(DataGridViewContentAlignment.MiddleLeft, HeaderAlignment(editor, "Kind"));
                }
                // Over values that stand on the right.
                DataGridViewCell length = editor.Cell("A-01", "Length");
                Assert.Equal(DataGridViewContentAlignment.MiddleRight,
                             editor.FormatCell(length.ColumnIndex, length.RowIndex, length.Value, new DataGridViewCellStyle()).CellStyle.Alignment);
            });
        }

        [Fact]
        public void SetList_keeps_the_header_s_unit_and_look_its_widths_and_every_column_s_place()
        {
            List<string> before = null;
            With((form, editor) =>
            {
                var bar = Assert.IsType<DataGridViewComboBoxColumn>(editor.Columns["Bar"]);
                Assert.Equal("Bar", bar.Name);
                Assert.Equal("Bar (mm)", bar.HeaderText);
                Assert.Equal(DataGridViewContentAlignment.MiddleRight, HeaderAlignment(editor, "Bar"));
                Assert.IsType<DataGridViewComboBoxColumn>(editor.Columns["Type"]);
                Assert.Equal("Type", editor.Columns["Type"].HeaderText);
                Assert.Equal(DataGridViewContentAlignment.MiddleLeft, HeaderAlignment(editor, "Type"));
                Assert.Equal(before, Places(editor));
                Fills(editor);
            }, e =>
            {
                before = Places(e);
                DataGridViewColumn old = e.Columns["Bar"];
                DataGridViewAutoSizeColumnMode mode = old.AutoSizeMode;
                int least = old.MinimumWidth, width = old.Width;
                float weight = old.FillWeight;
                e.SetList("Bar", new[] { "16", "20" }, v => v + " is not a bar size.");
                e.SetList("Type", new[] { "P1", "P2" }, v => v + " is not a pile type.");
                // The grid's handle laid the columns out before the read: the list column takes the old one's widths.
                DataGridViewColumn bar = e.Columns["Bar"];
                Assert.Equal(DataGridViewAutoSizeColumnMode.Fill, mode);
                Assert.Equal(mode, bar.AutoSizeMode);
                Assert.Equal(least, bar.MinimumWidth);
                Assert.Equal(weight, bar.FillWeight);
                Assert.Equal(width, bar.Width);
            });
        }

        [Fact]
        public void A_copy_of_whole_rows_carries_no_header_so_Excel_s_own_headers_stay_words_and_the_window_keeps_its_units()
        {
            With((form, editor) =>
            {
                editor.NewRowLineOn = true;
                editor.SelectAll();
                DataObject copied = editor.GetClipboardContent();
                string text = copied.GetText();
                Assert.Equal("A-01\t12000\t4\tP1\t16\tBored\r\nA-02\t14500\t6\tP2\t20\tDriven\r\n", text);
                Assert.Equal(new[] { DataFormats.UnicodeText, ExcelClipboard.ExactNumbersFormat },
                    copied.GetFormats(false).OrderBy(name => name, StringComparer.Ordinal));
                string csv = TextOf(copied.GetData(DataFormats.CommaSeparatedValue));
                string html = TextOf(copied.GetData(DataFormats.Html));
                foreach (string words in new[] { "Pile", "Length", "Span", "Count", "Type", "Bar", "Kind", "(mm)" })
                {
                    Assert.DoesNotContain(words, text);
                    Assert.DoesNotContain(words, csv);
                    Assert.DoesNotContain(words, html);
                }
                // The window still shows the units.
                Assert.Equal("Length (mm)", editor.Columns["Length"].HeaderText);
                Assert.Equal("Span (mm)", editor.Columns["Span"].HeaderText);
            }, e => e.AddDerived(Span()));
        }

        [Fact]
        public void Whole_rows_keep_hidden_columns_and_ignore_display_order()
        {
            With((form, editor) =>
            {
                editor.Columns["Count"].Visible = false;
                editor.Columns["Type"].DisplayIndex = editor.Columns["Length"].DisplayIndex;
                editor.SelectAll();
                Assert.Equal("A-01\t12000\t4\tP1\t16\tBored\r\nA-02\t14500\t6\tP2\t20\tDriven\r\n",
                    editor.GetClipboardContent().GetText());
            }, e => e.AddDerived(Span()));
        }

        [Fact]
        public void Whole_rows_apart_follow_one_another_in_the_last_reads_column_order()
        {
            With((form, editor) =>
            {
                var store = new InMemoryTableStore(TextHasher.Instance);
                store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow,
                    new[] { "Pile", "Type", "Extra", "Length", "Count" },
                    new[] {
                        new[] { T("A"), T("P1"), T("other"), N(10), N(4) },
                        new[] { T("B"), T("P2"), T("other"), N(20), N(5) },
                        new[] { T("C"), T("P3"), T("other"), N(30), N(6) }
                    });
                editor.Bind(store.Read(Piles).Snapshot);
                editor.ClearSelection();
                editor.Rows[2].Selected = true;
                editor.Rows[0].Selected = true;
                Assert.Equal("A\tP1\tother\t10\t4\r\nC\tP3\tother\t30\t6\r\n", editor.GetClipboardContent().GetText());
            });
        }

        [Fact]
        public void Whole_rows_round_trip_in_sheet_order_without_editing_added_columns()
        {
            With((form, editor) =>
            {
                var store = new InMemoryTableStore(TextHasher.Instance);
                store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow,
                    new[] { "First", "Pile", "Type", "Length", "Count", "Bar", "Kind", "Last" },
                    new[] {
                        new[] { T("a\t\"b\"\r\nc"), T("A"), T("P1"), N(10), N(4), N(16), T("Bored"), N(7) },
                        new[] { T("keep"), T("B"), T("P2"), N(20), N(5), N(20), T("Driven"), N(8) }
                    });
                editor.Bind(store.Read(Piles).Snapshot);
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                editor.Rows[0].Selected = true;
                string text = editor.GetClipboardContent().GetText();
                Assert.Equal("\"a\t\"\"b\"\"\r\nc\"\tA\tP1\t10\t4\t16\tBored\t7\r\n", text);
                var changed = new List<string>();
                editor.EditsCommitted += (_, e) => changed.AddRange(e.Edits.Select(edit => edit.Header));
                Assert.True(editor.PasteText(text));
                Assert.Empty(changed);
                editor.CurrentCell = editor.Rows[1].Cells["Pile"];
                Assert.True(editor.PasteText(text));
                Assert.Equal(new[] { "Pile", "Type", "Length", "Count", "Bar", "Kind" }, changed);
                editor.Rows[1].Selected = true;
                Assert.Equal("keep\tA\tP1\t10\t4\t16\tBored\t8\r\n", editor.GetClipboardContent().GetText());
            }, e => e.AddDerived(Span()));
        }

        [Fact]
        public void Copied_rows_know_their_columns_in_a_table_made_anew_and_after_a_column_has_gone()
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            string[] headers = { "Pile", "Mine", "Type", "Length", "Count", "Bar", "Kind" };
            CellValue[] Row(string pile, double length) => new[] { T(pile), T("note"), T("P1"), N(length), N(4), N(16), T("Bored") };
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, headers, new[] { Row("A", 10), Row("B", 20) });
            string text = null;
            With((form, editor) =>
            {
                editor.Rows[0].Selected = true;
                text = editor.GetClipboardContent().GetText();
            }, read: store.Read(Piles).Snapshot);

            // The user went to another page and back, and took the column out in Excel.
            store.Remove(Piles.TableId);
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, headers.Where(h => h != "Mine").ToArray(),
                new[] { Row("A", 10), Row("B", 20) }.Select(row => row.Where((value, i) => i != 1).ToArray()).ToArray());
            With((form, editor) =>
            {
                var changed = new List<string>();
                editor.EditsCommitted += (_, e) => changed.AddRange(e.Edits.Select(edit => edit.Header));
                editor.CurrentCell = editor.Rows[1].Cells["Pile"];
                Assert.True(editor.PasteText(text));
                Assert.Equal(new[] { "Pile", "Length" }, changed);
            }, read: store.Read(Piles).Snapshot);
        }

        [Fact]
        public void Copied_rows_go_by_place_in_another_table_and_after_a_copy_of_cells()
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            string[] headers = { "Pile", "Mine", "Type", "Length", "Count", "Bar", "Kind" };
            var rows = new[] {
                new[] { T("A"), T("note"), T("P1"), N(10), N(4), N(16), T("Bored") }, new[] { T("B"), T("note"), T("P2"), N(20), N(5), N(20), T("Driven") } };
            var twin = new TableSchema("twin", "Twin", Piles.KeyHeaders, Piles.Columns, Piles.Layout);
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, headers, rows);
            store.Add(twin.TableId, twin.DefaultName, TableSheetLayout.HeaderRow, headers, rows);
            With((form, editor) =>
            {
                using (var other = new TableEditor(twin, TableEditorColours.From(PackRegistry.ClayLight)))
                {
                    form.Controls.Add(other);
                    IntPtr unused = other.Handle;
                    other.Bind(store.Read(twin).Snapshot);
                    var changed = new List<string>();
                    other.EditsCommitted += (_, e) => changed.AddRange(e.Edits.Select(edit => edit.Header));
                    editor.EditsCommitted += (_, e) => changed.AddRange(e.Edits.Select(edit => edit.Header));
                    editor.Rows[0].Selected = true;
                    string text = editor.GetClipboardContent().GetText();
                    // The same columns, but the text is not this table's: it has a field more than the table shows, so it is refused.
                    other.CurrentCell = other.Rows[1].Cells["Pile"];
                    Assert.False(other.PasteText(text));
                    // A copy of cells is the last copy, whatever the clipboard is given after it.
                    editor.ClearSelection();
                    editor.CurrentCell = editor.Rows[1].Cells["Pile"];
                    editor.GetClipboardContent();
                    Assert.False(editor.PasteText(text));
                    Assert.Empty(changed);
                }
            }, read: store.Read(Piles).Snapshot);
        }

        [Fact]
        public void An_added_formula_copies_its_result_and_a_local_row_keeps_its_place_empty()
        {
            var raw = new RawTable(Piles.DefaultName, TableSheetLayout.HeaderRow, 7,
                new object[,] { { "Pile", "Length", "Count", "Type", "Bar", "Kind", "Total" } },
                1, new object[,] { { "A", 10d, 4d, "P1", 16d, "Bored", 40d } }, true);
            With((form, editor) =>
            {
                editor.Rows[0].Selected = true;
                Assert.Equal("A\t10\t4\tP1\t16\tBored\t40\r\n", editor.GetClipboardContent().GetText());
                editor.InsertRow(new Dictionary<string, CellValue> { ["Pile"] = T("B") });
                editor.ClearSelection();
                editor.Rows[1].Selected = true;
                Assert.Equal("B\t\t\t\t\t\t\r\n", editor.GetClipboardContent().GetText());
            }, read: TableReading.Read(Piles, raw, TextHasher.Instance));
        }

        [Fact]
        public void A_whole_row_keeps_the_full_number_with_the_tables_decimal_comma()
        {
            With((form, editor) =>
            {
                editor.NumberFormat = System.Globalization.CultureInfo.GetCultureInfo("de-DE").NumberFormat;
                editor.Rows[0].Selected = true;
                Assert.Equal("1.234,123456789", editor.Rows[0].Cells["Length"].FormattedValue);
                Assert.Equal("A\t1234,12345678901\t4\tP1\t16\tBored\r\n", editor.GetClipboardContent().GetText());
            }, read: Read(new[] { T("A"), N(1234.12345678901), N(4), T("P1"), N(16), T("Bored") }));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_block_or_cells_apart_keep_Windows_HTML(bool apart)
        {
            With((form, editor) =>
            {
                editor.ClearSelection();
                editor.Rows[0].Cells["Length"].Selected = true;
                editor.Rows[apart ? 1 : 0].Cells[apart ? "Type" : "Count"].Selected = true;
                DataObject copy = editor.GetClipboardContent();
                Assert.Equal(new[] { DataFormats.CommaSeparatedValue, DataFormats.Html, DataFormats.Text,
                    DataFormats.UnicodeText, ExcelClipboard.ExactNumbersFormat },
                    copy.GetFormats(false).OrderBy(name => name, StringComparer.Ordinal));
                Assert.Contains("12000", TextOf(copy.GetData(DataFormats.Html)));
                editor.Rows[0].Selected = true;
                if (apart) Assert.True(editor.GetClipboardContent().GetDataPresent(DataFormats.Html));
            });
        }

        [Theory]
        [InlineData(false, 1.234)]
        [InlineData(true, 1.234)]
        [InlineData(false, 12.71234567890123)]
        [InlineData(true, 12.71234567890123)]
        public void Excel_signs_can_change_between_copy_and_paste(bool whole, double number)
        {
            With((form, editor) =>
            {
                editor.NumberFormat = System.Globalization.CultureInfo.InvariantCulture.NumberFormat;
                editor.CurrentCell = editor.Rows[0].Cells["Length"];
                if (whole) editor.Rows[0].Selected = true;
                DataObject data = editor.GetClipboardContent();
                string text = data.GetText();
                Assert.Equal(whole ? "A\t" + number.ToString("G15", editor.NumberFormat) + "\t4\tP1\t16\tBored\r\n"
                    : number.ToString("G15", editor.NumberFormat), text);
                editor.NumberFormat = System.Globalization.CultureInfo.GetCultureInfo("de-DE").NumberFormat;
                editor.ClearSelection();
                editor.CurrentCell = editor.Rows[1].Cells[whole ? "Pile" : "Length"];
                Assert.True(editor.PasteFromClipboard(() => text, () => ExcelClipboard.ReadStream(data.GetData, data.GetDataPresent)));
                Assert.Equal(N(number), editor.EditorRows[1]["Length"]);
            }, read: Read(new[] { T("A"), N(number), N(4), T("P1"), N(16), T("Bored") },
                          new[] { T("B"), N(2), N(6), T("P2"), N(20), T("Driven") }));
        }

        private static List<ExactNumber> ExactOf(DataObject copy) =>
            ExactNumbers.Read(ExcelClipboard.ReadStream(copy.GetData, copy.GetDataPresent)).ToList();

        [Fact]
        public void The_exact_numbers_stand_beside_their_texts_past_holes_and_hidden_rows_and_columns()
        {
            With((form, editor) =>
            {
                editor.CurrentCell = null;
                editor.Rows[1].Visible = false;
                editor.Columns["Type"].Visible = false;
                editor.Columns["Bar"].DisplayIndex = editor.Columns["Length"].DisplayIndex;
                editor.ClearSelection();
                foreach (var (row, column) in new[] { (0, "Length"), (0, "Bar"), (2, "Count"), (3, "Length") })
                    editor.Rows[row].Cells[column].Selected = true;
                DataObject copy = editor.GetClipboardContent();
                List<string[]> block = TablePaste.ClipboardBlock(copy.GetText());
                List<ExactNumber> exact = ExactOf(copy);
                Assert.Equal(new[] { 1.5, 16.5, 4.25, 3.75 }.OrderBy(n => n), exact.Select(n => n.Value.Number).OrderBy(n => n));
                Assert.All(exact, n => Assert.Equal(n.Value.Number.ToString(editor.NumberFormat), block[n.Row][n.Column]));
            }, read: Read(new[] { T("A"), N(1.5), N(4), T("P1"), N(16.5), T("Bored") }, new[] { T("B"), N(2.5), N(5), T("P1"), N(17.5), T("Bored") },
                          new[] { T("C"), N(3.5), N(4.25), T("P1"), N(18.5), T("Bored") }, new[] { T("D"), N(3.75), N(7), T("P1"), N(19.5), T("Bored") }));
        }

        [Fact]
        public void Whole_rows_carry_the_exact_numbers_of_the_user_s_own_columns()
        {
            With((form, editor) =>
            {
                var store = new InMemoryTableStore(TextHasher.Instance);
                store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, new[] { "Mine", "Pile", "Length" },
                    new[] { new[] { N(1.234), T("A"), N(10) } });
                editor.Bind(store.Read(Piles).Snapshot);
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                editor.Rows[0].Selected = true;
                Assert.Equal(new[] { (0, 1.234), (2, 10d) }, ExactOf(editor.GetClipboardContent()).Select(n => (n.Column, n.Value.Number)));
            });
        }

        // Windows gives every cell the same box, and a list its own field: Ctrl+V in either arrives as WM_PASTE.
        [Fact]
        public void A_paste_message_goes_through_the_table_in_number_cells_and_lists_and_not_in_a_text_cell()
        {
            With((form, editor) =>
            {
                int reads = 0;
                editor.ReadCopiedText = () => { reads++; return "7"; };
                editor.ReadCopiedNumbers = () => null;
                foreach (var (row, column) in new[] { (0, "Length"), (1, "Count"), (0, "Bar"), (1, "Length"), (1, "Bar") })
                {
                    editor.CurrentCell = editor.Rows[row].Cells[column];
                    Assert.True(editor.BeginEdit(true));
                    Control box = editor.EditingControl;
                    if (box is TableChoiceBox choice) choice.SelectAll(); else ((TextBox)box).SelectAll();
                    int before = reads;
                    SendMessage(box is TableChoiceBox list ? list.ComboWindow(true) : box.Handle, 0x0302, IntPtr.Zero, IntPtr.Zero);
                    Assert.Equal((column, before + 1, "7"), (column, reads, box.Text));
                    Assert.True(editor.EndEdit());
                }
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                Assert.True(editor.BeginEdit(true));
                int last = reads;
                SendMessage(editor.EditingControl.Handle, 0x0302, IntPtr.Zero, IntPtr.Zero);
                Assert.Equal(last, reads);
                editor.CancelEdit();
            }, e => e.SetList("Bar", new[] { "16", "20" }, v => v + " is off the list."));
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Only_an_absent_private_format_calls_for_Excel_s_XML(bool privateCopy)
        {
            var data = new DataObject();
            data.SetData("XML Spreadsheet", false, new MemoryStream(Encoding.UTF8.GetBytes("<excel/>")));
            if (privateCopy)
                data.SetData(ExcelClipboard.ExactNumbersFormat, false, new MemoryStream(Encoding.UTF8.GetBytes("<ours/>")));
            var reads = new List<string>();
            string xml = ExcelClipboard.ReadStream(format =>
            {
                reads.Add(format);
                return data.GetData(format);
            }, data.GetDataPresent);
            Assert.Equal(privateCopy ? "<ours/>" : "<excel/>", xml);
            Assert.Equal(privateCopy ? new[] { ExcelClipboard.ExactNumbersFormat }
                : new[] { ExcelClipboard.ExactNumbersFormat, "XML Spreadsheet" }, reads);
        }

        [Fact]
        public void The_columns_fill_the_grid_and_share_the_room_left_by_their_own_widths()
        {
            With((form, editor) =>
            {
                Fills(editor);
                // The key and the × as wide as they need, and no wider.
                Assert.Equal(Least(editor.Columns["Pile"]), editor.Columns["Pile"].Width);
                Shares(editor);
            });
        }

        [Fact]
        public void A_grid_first_laid_out_narrower_than_its_columns_shares_a_wider_width_in_proportion()
        {
            // The UI lane's read of #1665: a window opened small and then sized. After a layout too narrow for the columns,
            // Windows gave every column the same pixels of the wider grid that followed.
            With((form, editor) =>
            {
                Assert.True(Taken(editor) > editor.ClientSize.Width, "The first layout fits the columns, so nothing is tested.");
                form.Width = 1100;
                Fills(editor);
                Shares(editor);
                form.Width = 300;
                form.Width = 1300;
                Fills(editor);
                Shares(editor);
            }, width: 300);
        }

        [Fact]
        public void An_open_editor_moves_with_its_cell_when_a_grid_first_laid_out_narrow_is_widened()
        {
            // #1665's gate (the tests' re-review, SHOULD-2): no test resized the grid while an editor was open. A window opened small
            // and then sized while a cell is typed in: the share by weight moves the cell, and Windows moves the open editor with each
            // width its fill sets (DataGridView.OnColumnWidthChanged).
            With((form, editor) =>
            {
                Assert.True(Taken(editor) > editor.ClientSize.Width, "The first layout fits the columns, so nothing is tested.");
                DataGridViewColumn bar = editor.Columns["Bar"];
                editor.CurrentCell = editor.Cell("A-01", "Bar");
                Assert.True(editor.BeginEdit(true));
                // A grid that is never shown marks no cell as displayed, and its cell rectangles are empty. So Bar's place is read from
                // the widths of the columns before it, and the editor's from its panel.
                int LeftOfBar() => editor.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && c.DisplayIndex < bar.DisplayIndex).Sum(c => c.Width);
                // The grid raises Resize once its own layout has placed the editor over Bar's cell, and before it shares the width by
                // weight.
                Rectangle windows = Rectangle.Empty;
                int windowsLeft = 0, windowsWidth = 0;
                editor.Resize += (s, e) =>
                {
                    windows = editor.EditingPanel.Bounds;
                    windowsLeft = LeftOfBar();
                    windowsWidth = bar.Width;
                };
                form.Width = 1100;
                Shares(editor);
                Assert.False(windows.IsEmpty, "The grid raised no Resize, so Windows' own share is not read.");
                Assert.True(LeftOfBar() != windowsLeft || bar.Width != windowsWidth,
                            $"Bar stood {windowsLeft} px in and {windowsWidth} px wide after Windows' own share and after the weights', so nothing is tested.");
                // The editor moves and widens by as much as its cell did.
                Assert.Equal(new Rectangle(windows.X + LeftOfBar() - windowsLeft, windows.Y, windows.Width + bar.Width - windowsWidth, windows.Height),
                             editor.EditingPanel.Bounds);
                editor.CancelEdit();
                editor.EndEdit();
            }, width: 300);
        }

        [Fact]
        public void A_wider_grid_widens_only_the_scrolled_columns_and_a_narrower_one_keeps_each_whole()
        {
            With((form, editor) =>
            {
                int pile = editor.Columns["Pile"].Width, delete = editor.DeleteColumn.Width;
                Dictionary<string, int> before = Scrolled.ToDictionary(c => c, c => editor.Columns[c].Width);

                form.Width += 500;
                Fills(editor);
                Assert.Equal(pile, editor.Columns["Pile"].Width);
                Assert.Equal(delete, editor.DeleteColumn.Width);
                foreach (string name in Scrolled) Assert.True(editor.Columns[name].Width > before[name], $"{name} stayed {before[name]} px.");

                // Narrower than the columns: each keeps its header and its widest value, and the grid scrolls.
                form.Width = 200;
                Assert.True(Taken(editor) > editor.ClientSize.Width, "The columns are cut to the grid's width.");
                Whole(editor);
                Assert.Equal(pile, editor.Columns["Pile"].Width);
                Assert.Equal(delete, editor.DeleteColumn.Width);
            });
        }

        [Fact]
        public void A_glyph_widens_its_filled_column_and_a_narrower_grid_keeps_the_glyph_s_room()
        {
            With((form, editor) =>
            {
                int least = editor.Columns["Type"].MinimumWidth;
                Assert.True(editor.SetFinding(editor.FindRow("A-01"), "Type", Severity.Error, "Unknown type."));
                DataGridViewCell cell = editor.Cell("A-01", "Type");
                Assert.True(least < cell.PreferredSize.Width, "The column's least width already holds the glyph, so nothing is tested.");
                Assert.True(editor.Columns["Type"].Width >= cell.PreferredSize.Width, "The glyph has no room.");
                Fills(editor);
                form.Width = 200;
                Assert.True(editor.Columns["Type"].Width >= cell.PreferredSize.Width, "Narrowed, the column lost the glyph's room.");
            }, read: WideTypeRead());
        }

        [Fact]
        public void A_glyph_that_widens_a_filled_column_takes_no_weight_from_the_columns()
        {
            // #1665's gate (code quality MUST-1): a filling column given a least width wider than its share took the room
            // from the filling columns after it, as a drag does, and Windows lowered their weights for good.
            With((form, editor) =>
            {
                // The glyph's room, measured on Count, whose header is wider than its values and their glyph. A glyph on a type would
                // give every cell of Type its room, A-01's too, and leave nothing to widen.
                DataGridViewCell six = editor.Cell("A-02", "Count");
                int plain = six.PreferredSize.Width, count = editor.Columns["Count"].MinimumWidth;
                Assert.True(editor.SetFinding(editor.FindRow("A-02"), "Count", Severity.Warning, "Check the count."));
                int glyph = six.PreferredSize.Width - plain;
                Assert.True(glyph > 1 && editor.Columns["Count"].MinimumWidth == count, "Count's glyph widened Count, so its room is not measured.");
                // Room for the glyph beside the widest type and one pixel more, of which Type takes only a share: the grid is narrowed
                // first, so every column stands at its least width, then widened. Windows takes weights only while the columns fit;
                // a grid that scrolls leaves each at its least width.
                int fixedPart = editor.RowHeadersWidth + editor.Columns["Pile"].Width + editor.DeleteColumn.Width;
                int needs = Scrolled.Sum(c => Least(editor.Columns[c]));
                form.Width = 200;
                form.Width += fixedPart + needs + glyph + 1 - editor.ClientSize.Width;
                Dictionary<string, float> weights = Scrolled.ToDictionary(c => c, c => editor.Columns[c].FillWeight);
                int before = editor.Columns["Type"].Width, least = editor.Columns["Type"].MinimumWidth;

                Assert.True(editor.SetFinding(editor.FindRow("A-01"), "Type", Severity.Error, "Unknown type."));
                DataGridViewCell cell = editor.Cell("A-01", "Type");
                Assert.True(cell.PreferredSize.Width > before,
                            $"The glyph fits Type's share, so nothing is tested: Type was {before} px over a least width of {least}; the glyph "
                            + $"takes {glyph} px, and the cell wants {cell.PreferredSize.Width}.");
                Assert.True(editor.Columns["Type"].Width >= cell.PreferredSize.Width, "The glyph has no room.");
                Assert.True(Taken(editor) <= editor.ClientSize.Width, "The grid scrolls, so no weight could change and nothing is tested.");
                foreach (string name in Scrolled)
                    Assert.True(weights[name] == editor.Columns[name].FillWeight,
                                $"{name} weighs {editor.Columns[name].FillWeight} after Type's glyph; it weighed {weights[name]}.");
            }, read: WideTypeRead());
        }

        [Fact]
        public void A_column_a_glyph_widened_still_fills_a_wider_grid()
        {
            // #1665's gate (the tests' re-review, SHOULD-1): Widen takes a filling column out of the fill while it raises the column's
            // least width, then puts it back. Left out of the fill, the column kept its width while the grid widened, until the next Bind.
            With((form, editor) =>
            {
                DataGridViewColumn type = editor.Columns["Type"];
                int least = type.MinimumWidth;
                Assert.True(editor.SetFinding(editor.FindRow("A-01"), "Type", Severity.Error, "Unknown type."));
                Assert.True(type.MinimumWidth > least, "The glyph fits Type's least width, so Type never left the fill and nothing is tested.");
                int before = type.Width;
                form.Width += 300;
                Fills(editor);
                Assert.True(type.Width > before, $"Type stayed {before} px in a grid 300 px wider.");
            }, read: WideTypeRead());
        }

        [Fact]
        public void A_recompute_that_widens_a_derived_column_takes_no_weight_from_the_columns_after_it()
        {
            // #1665's gate (code quality MUST-1): a recompute fits the derived columns alone, and each widening left the columns
            // after them narrower, until the grid scrolled at a width where every column fits.
            bool wide = false;
            var span = new DerivedColumn("Span", "Length",
                                         rows => rows.Select(r => wide ? T("A value wider than this column's share of the grid") : N(500)).ToList(),
                                         numeric: true, unit: "mm");
            With((form, editor) =>
            {
                string[] others = { "Length", "Count", "Type", "Bar", "Kind" };
                Dictionary<string, float> weights = others.ToDictionary(c => c, c => editor.Columns[c].FillWeight);
                Dictionary<string, int> widths = others.ToDictionary(c => c, c => editor.Columns[c].Width);
                int narrow = editor.Columns["Span"].Width;
                for (int i = 1; i <= 8; i++)
                {
                    wide = true;
                    editor.RecomputeDerived();
                    if (i == 1) Assert.True(Least(editor.Columns["Span"]) > narrow, "The wide value fits Span's share, so nothing is tested.");
                    Whole(editor);
                    wide = false;
                    editor.RecomputeDerived();
                    foreach (string name in others)
                        Assert.True(weights[name] == editor.Columns[name].FillWeight,
                                    $"{name} weighs {editor.Columns[name].FillWeight} after {i} widenings of Span; it weighed {weights[name]}.");
                }
                // Back to its narrow values, every column stands where it stood, and a wider grid fills to its edge.
                foreach (string name in others) Assert.Equal(widths[name], editor.Columns[name].Width);
                form.Width += 300;
                Fills(editor);
            }, e => e.AddDerived(span));
        }

        [Theory]
        [InlineData("Kind")]
        [InlineData("Bar")]
        public void A_glyph_that_widens_a_column_brings_no_scroll_bar_where_the_columns_have_room(string column)
        {
            Sta.Run(() =>
            {
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(1000, 400) })
                using (var table = new TableView(Piles, WindowTheme.From(PackRegistry.ClayLight), 96, null))
                {
                    form.Controls.Add(table);
                    table.Dock = DockStyle.Fill;
                    form.Show();
                    table.Bind(PilesRead());
                    TableEditor editor = table.Editor;
                    Assert.True(editor.SetFinding(editor.EditorRows[0], column, Severity.Warning, "Long."));
                    Application.DoEvents();
                    Assert.False(editor.Controls.OfType<HScrollBar>().Single().Visible);
                    Fills(editor);
                }
            });
        }

        [Fact]
        public void A_view_counts_a_scroll_bar_only_where_its_columns_least_widths_overflow_it()
        {
            Sta.Run(() =>
            {
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(1400, 400) })
                using (var table = new TableView(Piles, WindowTheme.From(PackRegistry.ClayLight), 96, null))
                {
                    form.Controls.Add(table);
                    IntPtr made = form.Handle;
                    IntPtr own = table.Editor.Handle;
                    table.Width = 1200;
                    table.Bind(PilesRead());
                    TableEditor editor = table.Editor;
                    // The card's edge takes a pixel at each side (#1698).
                    int least = 2
                                + editor.Columns.Cast<DataGridViewColumn>().Sum(c => c == editor.DeleteColumn ? c.Width : Least(c));
                    int fits = table.GetPreferredSize(new Size(1200, 0)).Height;
                    // Narrower than the columns are at 1,200 px, but as wide as their least widths: they shrink, and no scroll bar shows.
                    Assert.Equal(fits, table.GetPreferredSize(new Size(least, 0)).Height);
                    // Under the scroll bar the edge is its own line; under a row it lies on the row's.
                    Assert.Equal(fits + SystemInformation.HorizontalScrollBarHeight + 1, table.GetPreferredSize(new Size(least - 1, 0)).Height);
                    // Laid out at that width, the grid takes it whole.
                    table.Width = least;
                    Assert.Equal(editor.ClientSize.Width, Taken(editor));
                    Whole(editor);
                }
            });
        }
    }
}
