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
        public void Notes_of_thousands_of_lines_still_open()
        {
            // A cell holds up to 32,767 characters, so its lines can stand taller than Windows lets a row be (65,536 pixels).
            With(1000, (store, table) => Assert.True(Grid(table).Rows[Notes].Height > 10000), (Notes, new string('\n', 32000)));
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

        [Fact]
        public void No_pick_and_no_refused_choice_moves_a_column()
        {
            int[] blank = null;
            With(1000, (store, table) => blank = Widths(table));
            foreach (string laps in new[] { "Even", "One lap above the zone", "At the zone's top", "a word the list does not hold, and a long one" })
                foreach (string turns in new[] { "None", "One and a half turns at each of its two ends" })
                    With(1000, (store, table) => Assert.Equal(blank, Widths(table)), (Laps, laps), (Turns, turns));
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
