using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// How a record fits its columns and rows to what they hold, and what a paste puts in its editor (#1504, from #1132's
    /// study): a long text wraps in Value and moves no column, a list's choices wrap whole in Unit, and a paste reads
    /// Excel's clipboard as the grid does. No window is shown, and no test touches the user's clipboard.
    /// </summary>
    public partial class TableRecordTypingTests
    {
        private const int WmPaste = 0x0302;
        private const string Sentence = "Low strain integrity test on every pile, cross-hole sonic logging on one pile in ten, "
                                        + "and one static load test to 150 % of the working load.";

        private static readonly TableSchema Kinds = new TableSchema("kinds", "Kinds", new string[0], new[]
        {
            new ColumnSpec("Stock length", ColumnType.Number, true, unit: "mm"),
            new ColumnSpec("Laps", ColumnType.Choice, false,
                           choices: new[] { "Even", "One lap above the zone", "At the zone's top" }),
            new ColumnSpec("Turns", ColumnType.Choice, false, choices: new[] { "None", "One and a half turns at each of its two ends" }),
            new ColumnSpec("Grade", ColumnType.Text, false),
            new ColumnSpec("Tests", ColumnType.Text, false, longText: true),
            new ColumnSpec("Notes", ColumnType.Text, false, longText: true, lines: true),
        }, new TableSheetLayout("Kinds"));

        private static readonly RecordSection[] KindSections =
        {
            new RecordSection("All", null, Kinds.Columns.Select(c => RecordRow.Column(c.Header, "The engineer")).ToArray()),
        };

        private const int Laps = 1, Turns = 2, Grade = 3, Tests = 4, Notes = 5;

        private static void With(int width, Action<InMemoryTableStore, TableView> act, params (int Column, string Text)[] texts)
        {
            Application.DoEvents();
            var row = new CellValue[Kinds.Columns.Count];
            row[Stock] = CellValue.FromNumber(12000);
            foreach ((int column, string text) in texts) row[column] = CellValue.FromText(text);
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Kinds.TableId, Kinds.DefaultName, TableSheetLayout.HeaderRow,
                      Kinds.Columns.Select(c => c.Header).ToArray(), new[] { row });
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi(), new FakeControlThemeApi()))
            using (var form = new Form { ShowInTaskbar = false, ClientSize = new Size(width, 700) })
            {
                IntPtr made = window.Handle;
                window.SetContent(view.Root);
                TableView table = view.CreateTable(Kinds);
                table.Dock = DockStyle.Fill;
                form.Controls.Add(table);
                table.ShowAsRecord(KindSections);
                IntPtr handle = form.Handle;
                form.CreateControl();
                handle = table.Record.Handle;
                handle = table.Record.Grids[0].Handle;
                var edits = new EditService(new[] { Kinds }, store, TextHasher.Instance);
                edits.Reload();
                table.Bind(edits.Current.Tables[Kinds.TableId]);
                table.Record.ReadClipboard = () => throw new InvalidOperationException("A test reads no clipboard but its own.");
                using (TableEdits.Attach(table, edits, Kinds.TableId)) act(store, table);
            }
        }

        private static DataGridView Grid(TableView table) => table.Record.Grids[0];

        private static int[] Widths(TableView table) =>
            new[] { TableRecord.ColumnName, TableRecord.ValueName, TableRecord.UnitName }.Select(n => Grid(table).Columns[n].Width).ToArray();

        private static TextBox Open(TableView table, int row)
        {
            DataGridView grid = Grid(table);
            grid.Focus();
            grid.CurrentCell = grid.Rows[row].Cells[TableRecord.ValueName];
            Assert.True(grid.BeginEdit(true));
            grid.NotifyCurrentCellDirty(true);
            return Assert.IsAssignableFrom<TextBox>(grid.EditingControl);
        }

        private static void Paste(TextBox box) => SendMessage(box.Handle, WmPaste, IntPtr.Zero, IntPtr.Zero);

        [Theory]
        [InlineData(1000)]
        [InlineData(560)]
        public void A_long_text_moves_no_column_and_its_row_grows_to_show_it_whole(int width)
        {
            int[] blank = null;
            int plain = 0;
            With(width, (store, table) => { blank = Widths(table); plain = Grid(table).Rows[Tests].Height; });
            With(width, (store, table) =>
            {
                Assert.Equal(blank, Widths(table));
                DataGridViewRow row = Grid(table).Rows[Tests];
                Assert.True(row.Height > plain, row.Height + " against " + plain);
                Assert.True(row.Height >= row.GetPreferredHeight(row.Index, DataGridViewAutoSizeRowMode.AllCells, true));
                Assert.Equal(plain, Grid(table).Rows[Stock].Height);
            }, (Tests, Sentence));
        }

        [Fact]
        public void A_text_that_is_not_long_widens_Value_to_half_of_what_is_left_and_then_wraps()
        {
            With(1000, (store, table) =>
            {
                int[] widths = Widths(table);
                Assert.Equal((table.Record.ClientSize.Width - widths[0] - widths[2]) / 2, widths[1]);
                Assert.True(Grid(table).Rows[Grade].Height > Grid(table).Rows[Stock].Height);
            }, (Grade, Sentence));
        }

        [Fact]
        public void The_row_grows_as_a_long_text_is_typed_and_Escape_gives_its_height_back()
        {
            With(1000, (store, table) =>
            {
                table.FindForm().Show();
                DataGridView grid = Grid(table);
                int plain = grid.Rows[Tests].Height;
                TextBox box = Open(table, Tests);
                box.Text = "Short";
                Assert.Equal(plain, grid.Rows[Tests].Height);
                box.Text = string.Join(" ", Enumerable.Repeat("A long project name that goes past one line", 2));
                Assert.True(grid.Rows[Tests].Height > plain);
                // The last character's line stands whole in the box, and the first line is still in it.
                Point last = box.GetPositionFromCharIndex(box.TextLength - 1);
                int lines = box.GetLineFromCharIndex(box.TextLength - 1);
                Assert.True(lines > 1, "the text did not wrap");
                int one = (last.Y - box.GetPositionFromCharIndex(0).Y) / lines;
                Assert.True(last.Y + one <= box.ClientSize.Height, last.Y + " and " + one + " in " + box.ClientSize.Height);
                Assert.InRange(box.GetPositionFromCharIndex(0).Y, 0, box.Font.Height);
                grid.CancelEdit();
                grid.EndEdit();
                Assert.Equal(plain, grid.Rows[Tests].Height);
            });
        }

        [Fact]
        public void A_saved_text_opened_again_shows_its_last_line_whatever_its_length()
        {
            var cut = new System.Collections.Generic.List<string>();
            const string words = "A long project name that goes past the width of one line in Settings and on to a few more of them";
            foreach (int length in new[] { 32, 48, 64, 80 })
            {
                string text = words.Substring(0, length).Trim();
                With(1000, (store, table) =>
                {
                    table.FindForm().Show();
                    TextBox box = Open(table, Notes);
                    Assert.Equal(text, box.Text);
                    int lines = box.GetLineFromCharIndex(box.TextLength - 1);
                    if (lines == 0) return;
                    int first = box.GetPositionFromCharIndex(0).Y, last = box.GetPositionFromCharIndex(box.TextLength - 1).Y;
                    if (first < 0 || last + (last - first) / lines > box.ClientSize.Height) cut.Add(length + ": " + first + " to " + last + " in " + box.ClientSize.Height);
                    Grid(table).CancelEdit();
                    Grid(table).EndEdit();
                }, (Notes, text));
            }
            Assert.True(cut.Count == 0, string.Join("; ", cut));
        }

        [Fact]
        public void The_page_follows_the_caret_when_lines_are_pasted_at_once_and_as_a_key_moves_it()
        {
            With(1000, (store, table) =>
            {
                table.FindForm().Show();
                table.FindForm().Height = 260;
                Application.DoEvents();
                table.FindForm().Activate();
                TableRecord page = table.Record;
                Assert.True(page.VerticalScroll.Visible, "the page is short enough to scroll");
                TextBox box = Open(table, Notes);
                box.Text = "One\r\nTwo\r\nThree\r\nFour";
                box.Select(box.TextLength, 0);
                page.ReadClipboard = () => "\nFive\nSix\nSeven\nEight";
                Paste(box);
                Assert.EndsWith("Eight", box.Text);
                AssertInSight(page, box, box.Text.IndexOf("Eight", StringComparison.Ordinal));

                // A key that grows no row brings the caret's line back too.
                page.AutoScrollPosition = Point.Empty;
                // Reactivating the form can scroll the editor back into view before Left gets a chance to do it.
                page.PerformLayout();
                Assert.False(InSight(page, box, box.Text.IndexOf("Eight", StringComparison.Ordinal)), "the test scrolls it away");
                SendMessage(box.Handle, WmKeyDown, (IntPtr)(int)Keys.Left, IntPtr.Zero);
                AssertInSight(page, box, box.Text.IndexOf("Eight", StringComparison.Ordinal));
            });
        }

        private const int WmKeyDown = 0x0100;

        private static bool InSight(TableRecord page, TextBox box, int index)
        {
            int top = page.PointToClient(box.PointToScreen(box.GetPositionFromCharIndex(index))).Y;
            return top >= 0 && top + box.Font.Height - 1 <= page.ClientSize.Height;
        }

        private static void AssertInSight(TableRecord page, TextBox box, int index) =>
            Assert.True(InSight(page, box, index), page.PointToClient(box.PointToScreen(box.GetPositionFromCharIndex(index))) + " in " + page.ClientSize
                                                   + " scrolled " + page.AutoScrollPosition + " of " + page.DisplayRectangle);

        [Fact]
        public void A_row_typed_in_grows_no_taller_than_the_page()
        {
            With(1000, (store, table) =>
            {
                table.FindForm().Show();
                TextBox box = Open(table, Notes);
                box.Text = string.Join("\r\n", Enumerable.Repeat("A line", 500));
                Assert.InRange(Grid(table).Rows[Notes].Height, table.Record.ClientSize.Height - 20, table.Record.ClientSize.Height);
            });
        }

        [Fact]
        public void Notes_of_thousands_of_lines_still_open()
        {
            // A cell holds up to 32,767 characters, so its lines can stand taller than Windows lets a row be (65,536 pixels).
            With(1000, (store, table) => Assert.InRange(Grid(table).Rows[Notes].Height, 10000, 65536), (Notes, new string('\n', 32000)));
        }

        [Fact]
        public void The_fit_follows_the_record_s_width()
        {
            With(1000, (store, table) =>
            {
                int before = Widths(table)[1];
                table.FindForm().ClientSize = new Size(700, 700);
                Assert.True(Widths(table)[1] < before);
            }, (Grade, Sentence));
        }

        [Theory]
        [InlineData(520)]
        [InlineData(400)]
        [InlineData(340)]
        public void A_narrow_record_never_cuts_a_number_and_Unit_s_lists_give_way(int width)
        {
            int wide = 0;
            With(1000, (store, table) => wide = Widths(table)[2]);
            With(width, (store, table) =>
            {
                DataGridView grid = Grid(table);
                int[] widths = Widths(table);
                Assert.True(widths[1] >= grid.Rows[Stock].Cells[TableRecord.ValueName].PreferredSize.Width, string.Join(" ", widths));
                Assert.True(widths[2] <= wide);
                // Unit gives way only for want of room, and a list it cannot hold on a line grows its row.
                Assert.True(widths[2] == wide || widths.Sum() >= table.Record.ClientSize.Width, string.Join(" ", widths) + " in " + table.Record.ClientSize.Width);
                DataGridViewRow laps = grid.Rows[Laps];
                Assert.True(laps.Height >= laps.GetPreferredHeight(laps.Index, DataGridViewAutoSizeRowMode.AllCells, true));
            }, (Tests, Sentence), (Grade, Sentence));
        }

        [Fact]
        public void Where_the_three_columns_do_not_fit_Unit_narrows_and_its_lists_wrap_on()
        {
            int[] fits = null;
            With(340, (store, table) => fits = Widths(table));
            With(fits.Sum() - 10, (store, table) =>
            {
                int[] widths = Widths(table);
                string all = string.Join(" ", widths) + " against " + string.Join(" ", fits);
                Assert.True(widths[1] >= Grid(table).Rows[Stock].Cells[TableRecord.ValueName].PreferredSize.Width, all);
                Assert.True(widths[2] < fits[2], all);
                Assert.True(widths.Sum() <= table.Record.ClientSize.Width, all);
            });
        }

        [Fact]
        public void The_fit_leaves_out_the_room_kept_at_the_page_s_edge()
        {
            With(1000, (store, table) =>
            {
                table.Record.EdgeRoom = 40;
                int[] widths = Widths(table);
                Assert.Equal((table.Record.ClientSize.Width - 40 - widths[0] - widths[2]) / 2, widths[1]);
            }, (Grade, Sentence));
        }

        [Fact]
        public void A_sentence_in_a_number_s_cell_leaves_every_column_in_view()
        {
            With(1000, (store, table) => Assert.True(Widths(table).Sum() < table.Record.ClientSize.Width, string.Join(" ", Widths(table))), (Stock, Sentence));
        }

        [Fact]
        public void No_pick_and_no_refused_choice_moves_a_column()
        {
            int[] blank = null;
            With(1000, (store, table) => blank = Widths(table));
            foreach (string laps in new[] { "Even", "One lap above the zone", "At the zone's top", "a word the list does not hold, and a long one" })
                foreach (string turns in new[] { "None", "One and a half turns at each of its two ends" })
                    With(1000, (store, table) => Assert.Equal(blank, Widths(table)), (Laps, laps), (Turns, turns));
        }

        [Theory]
        [InlineData(Laps, "Even", TableRecord.UnitName)]                                              // a list's other choices, in Unit
        [InlineData(Turns, "One and a half turns at each of its two ends", TableRecord.ValueName)]    // a pick wider than the first, in Value
        [InlineData(Turns, "None", TableRecord.UnitName)]                                             // two choices: the other one, in Unit
        public void A_choice_wider_than_its_column_wraps_and_its_row_grows_so_none_is_cut(int column, string pick, string cell)
        {
            With(1000, (store, table) =>
            {
                DataGridViewRow row = Grid(table).Rows[column];
                Assert.Equal(DataGridViewTriState.True, row.Cells[cell].InheritedStyle.WrapMode);
                Assert.True(row.Height > Grid(table).Rows[Stock].Height);
                Assert.True(row.Height >= row.GetPreferredHeight(row.Index, DataGridViewAutoSizeRowMode.AllCells, true));
            }, (column, pick));
        }

        [Fact]
        public void A_list_s_choices_break_only_after_a_dot_and_the_shown_one_is_not_among_them()
        {
            ColumnSpec laps = Kinds.Columns[Laps];
            string held = ((char)0xA0).ToString();
            Assert.Equal("One lap above the zone".Replace(" ", held) + held + "· " + "At the zone's top".Replace(" ", held),
                         TableRecord.UnitOf(laps, "Even"));
            // The shown one is found as the core finds it: in other capitals, or with a no-break space.
            Assert.Equal("Even" + held + "· " + "At the zone's top".Replace(" ", held),
                         TableRecord.UnitOf(laps, "ONE lap above" + held + "the zone"));
            // One that Unit cannot hold whole keeps its spaces, to wrap at them.
            Assert.Equal("One lap above the zone" + held + "· " + "At the zone's top".Replace(" ", held),
                         TableRecord.UnitOf(laps, "Even", c => c.Length < 20));
            Assert.Equal("One and a half turns at each of its two ends", TableRecord.UnitOf(Kinds.Columns[Turns], "None"));
        }

        [Fact]
        public void A_choice_is_found_with_a_no_break_space_in_it()
        {
            Assert.Equal("At the zone's top", Kinds.Columns[Laps].FindChoice(CellValue.FromText("At the zone's top".Replace(' ', (char)0xA0))));
        }

        [Fact]
        public void Typing_a_long_text_sizes_its_row_and_the_store_holds_it()
        {
            With(1000, (store, table) =>
            {
                int plain = Grid(table).Rows[Tests].Height;
                int[] widths = Widths(table);
                Open(table, Tests).Text = Sentence;
                Assert.True(Grid(table).EndEdit());
                Assert.True(Grid(table).Rows[Tests].Height > plain);
                Assert.Equal(widths, Widths(table));
                Assert.Equal(Sentence, store.Read(Kinds).Snapshot.Rows[0]["Tests"].ToString());
            });
        }

        [Fact]
        public void Lines_typed_in_Excel_show_one_to_a_line_and_go_back_as_Excel_keeps_them()
        {
            With(1000, (store, table) =>
            {
                TextBox box = Open(table, Notes);
                Assert.Equal("one\r\ntwo", box.Text);
                Assert.False(box.AcceptsReturn);
                // Unchanged, nothing leaves.
                Assert.True(Grid(table).EndEdit());
                Assert.Equal(0, store.Calls);

                Open(table, Notes).Text = "one\r\ntwo\r\nthree";
                Assert.True(Grid(table).EndEdit());
                Assert.Equal("one\ntwo\nthree", store.Read(Kinds).Snapshot.Rows[0]["Notes"].ToString());
            }, (Notes, "one\ntwo"));
        }

        [Fact]
        public void A_text_a_macro_wrote_with_its_own_line_breaks_is_not_rewritten_by_Escape()
        {
            With(1000, (store, table) =>
            {
                Open(table, Notes);
                Grid(table).CancelEdit();
                Assert.True(Grid(table).EndEdit());
                Assert.Equal(0, store.Calls);
            }, (Notes, "one\r\ntwo"));
        }

        [Theory]
        [InlineData("C40\r\n", false, "C40")]                                   // Excel ends a copy with a line break
        [InlineData("\"a \"\"b\"\"\nc\"\r\n", false, "a \"b\"")]               // a quoted cell; a one-line value stops at its first line
        [InlineData("\"one\ntwo\"\r\n", true, "one\r\ntwo")]
        [InlineData("one\r\ntwo\r\n", true, "one\r\ntwo")]                       // text from another program
        [InlineData("a\tb\r\nc\r\n", false, "a\tb")]
        [InlineData("", true, "")]
        public void A_paste_is_read_as_the_grid_reads_Excel_s_clipboard(string clipboard, bool lines, string pasted)
        {
            Assert.Equal(pasted, TableRecord.Pasted(clipboard, lines));
        }

        [Fact]
        public void A_paste_goes_into_the_open_editor_by_its_column_s_kind()
        {
            With(1000, (store, table) =>
            {
                table.Record.ReadClipboard = () => "one\r\ntwo\r\n";
                // From a one-line value to a wrapping one the box's window is made again, and the reader follows it.
                Open(table, Stock);
                Assert.True(Grid(table).EndEdit());
                TextBox box = Open(table, Notes);
                Paste(box);
                Assert.Equal("one\r\ntwo", box.Text);
                Assert.True(Grid(table).EndEdit());
                Assert.Equal("one\ntwo", store.Read(Kinds).Snapshot.Rows[0]["Notes"].ToString());

                box = Open(table, Grade);
                Paste(box);
                Assert.Equal("one", box.Text);
            });
        }

        [Fact]
        public void A_clipboard_another_program_holds_refuses_the_paste_on_the_row_until_one_is_read()
        {
            With(1000, (store, table) =>
            {
                table.Record.ReadClipboard = () => throw new ExternalException("held");
                TextBox box = Open(table, Grade);
                box.Text = "C40";
                DataGridViewCell value = Grid(table).Rows[Grade].Cells[TableRecord.ValueName];
                string tip = value.ToolTipText;
                Paste(box);
                Assert.Equal("C40", box.Text);
                Assert.True(Grid(table).IsCurrentCellInEditMode);
                Assert.Equal(table.Editor.Words.Prefixed(mbi.platform.validation.Severity.Error, table.Editor.Words.ClipboardBusy), value.ToolTipText);
                Assert.NotEqual(tip, value.ToolTipText);
                // Seen without a hover: the row takes the error's colour.
                Assert.Equal(TableEditorColours.For(Light).Error.Value, value.Style.ForeColor);

                table.Record.ReadClipboard = () => string.Empty;
                Paste(box);
                Assert.Equal("C40", box.Text);
                Assert.Equal(tip, value.ToolTipText);

                // The editor closing takes a refusal back too.
                table.Record.ReadClipboard = () => throw new ExternalException("held");
                Paste(box);
                Assert.True(Grid(table).EndEdit());
                Assert.NotEqual(table.Editor.Words.Prefixed(mbi.platform.validation.Severity.Error, table.Editor.Words.ClipboardBusy), value.ToolTipText);
            });
        }

        [Fact]
        public void Only_a_text_column_holds_long_texts_and_only_a_long_text_lines()
        {
            Assert.Throws<ArgumentException>(() => new ColumnSpec("N", ColumnType.Number, false, longText: true));
            Assert.Throws<ArgumentException>(() => new ColumnSpec("T", ColumnType.Text, false, lines: true));
        }
    }
}
