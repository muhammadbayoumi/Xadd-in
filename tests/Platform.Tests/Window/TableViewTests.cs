using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The window's table for a module (R4, #310; IShellContext.CreateTable): made by the view in its colours and at its DPI,
    /// drawn again when either changes, and showing the shell's empty state under its headers while it holds no row (#915).
    /// No window is shown: handles are made, and nothing is drawn on screen.
    /// </summary>
    public partial class TableViewTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);
        private static readonly WindowTheme Dark = WindowTheme.From(PackRegistry.ClayDark);

        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        private static TableSnapshot Read(params CellValue[][] rows)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, Piles.Columns.Select(c => c.Header).ToArray(), rows);
            return store.Read(Piles).Snapshot;
        }

        private static TableSnapshot TwoPiles() => Read(
            new[] { CellValue.FromText("A-01"), CellValue.FromNumber(12) },
            new[] { CellValue.FromText("A-02"), CellValue.FromNumber(14) });

        // A view over a window whose handle is made, never shown, with one table put in a form as a body would be.
        private static void With(WindowTheme theme, Action<TestWindow, WindowView, TableView> act)
        {
            var api = new FakeControlThemeApi();
            using (var window = new TestWindow())
            using (var view = new WindowView(window, theme, new DrawnFrameTests.FakeApi(), api))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                TableView table = view.CreateTable(Piles);
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(800, 400) })
                {
                    table.Dock = DockStyle.Fill;
                    form.Controls.Add(table);
                    IntPtr made = form.Handle;
                    table.PerformLayout();
                    act(window, view, table);
                }
            }
        }

        [Fact]
        public void A_new_table_is_drawn_in_the_window_s_pack_and_holds_its_empty_state_under_the_headers()
        {
            With(Dark, (window, view, table) =>
            {
                Assert.Equal(PackRegistry.ClayDark.Id, table.Editor.Colours.Name);
                Assert.Equal(Dark.Background, table.BackColor);
                Assert.True(table.ShowsEmpty);
                Control empty = table.EmptyStateControl;
                Assert.IsType<EmptyState>(empty);
                Assert.Equal(0, table.Controls.GetChildIndex(empty));
                // The headers stay (#915): the empty state starts under them and covers the rest.
                Assert.Equal(table.Editor.Top + table.Editor.ColumnHeadersHeight, empty.Top);
                // Inside the card's edge and over its rounded corners (#1698).
                Assert.Equal(table.ClientSize.Height - 12, empty.Bottom);
                Assert.Equal(table.ClientSize.Width - 2, empty.Width);
                Assert.Equal(TableEditorWords.Pending, WordsOf(empty));
                Assert.Contains(table, view.Tables);
            });
        }

        [Fact]
        public void A_module_sets_the_grid_up_through_the_table_and_never_reaches_the_grid_itself()
        {
            // #975's gate: the editor's own Bind or BeginLoading would leave the empty state stale, and its Colours would
            // bypass the window's theme, so a module gets only the setup members.
            Assert.Null(typeof(TableView).GetProperty(nameof(TableView.Editor), System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance));
            With(Light, (window, view, table) =>
            {
                var excel = new System.Globalization.NumberFormatInfo { NumberDecimalSeparator = "," };
                table.NumberFormat = excel;
                Assert.Same(excel, table.Editor.NumberFormat);
                Assert.Same(excel, table.NumberFormat);

                table.AddDerived(new DerivedColumn("Twice", "Length", rows => rows.Select(r => CellValue.FromNumber(2)).ToList()));
                Assert.True(table.Editor.Columns.Contains("Twice"));

                // Each reaches the grid, which refuses a column it does not hold.
                Assert.Throws<ArgumentException>(() => table.SetTip("No such column", new ColumnTip("Tip", "Words")));
                Assert.Throws<ArgumentException>(() => table.SetFallback(new BlankFallback("No such column", r => CellValue.FromNumber(1), "One")));
            });
        }

        [Fact]
        public void A_module_hears_the_row_delete_the_grid_asks_for_and_stops_hearing_it_once_it_unsubscribes()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                var asked = new System.Collections.Generic.List<TableEditorRow>();
                EventHandler<RowDeleteEventArgs> hear = (s, e) => asked.AddRange(e.Rows);
                table.DeleteRequested += hear;
                ClickDelete(table, 1);
                Assert.Equal(new[] { table.Editor.EditorRows[1] }, asked);

                table.DeleteRequested -= hear;
                ClickDelete(table, 0);
                Assert.Single(asked);
            });
        }

        // The grid's × as a click reaches it: OnCellContentClick, which is protected.
        private static void ClickDelete(TableView table, int row)
        {
            int delete = table.Editor.Columns["mbi.delete"].Index;
            typeof(TableEditor).GetMethod("OnCellContentClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(table.Editor, new object[] { new DataGridViewCellEventArgs(delete, row) });
        }

        [Fact]
        public void A_read_with_rows_hides_the_empty_state_and_one_with_none_shows_it_again()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                Assert.False(table.ShowsEmpty);
                Assert.Equal(2, table.Editor.RowCount);

                table.BeginLoading();
                Assert.True(table.Editor.IsLoading);
                Assert.False(table.ShowsEmpty);

                table.Bind(Read());
                Assert.True(table.ShowsEmpty);
            });
        }

        [Fact]
        public void The_empty_state_says_the_module_s_words_and_offers_its_action()
        {
            With(Light, (window, view, table) =>
            {
                int pressed = 0;
                var add = new PageAction("rebarx.piles.add", "Add pile", null, new ButtonAction(() => pressed++));
                table.SetEmpty("No piles yet.", null, add);

                Assert.Equal("No piles yet.", WordsOf(table.EmptyStateControl));
                Button action = Descendants(table.EmptyStateControl).OfType<Button>().Single(b => b.Name == "C1.action");
                Assert.Equal("Add pile", action.Text);
                // As a click: PerformClick does nothing in a window that is never shown.
                typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(action, new object[] { EventArgs.Empty });
                Assert.Equal(1, pressed);

                table.SetEmpty(null, null, null);
                Assert.Equal(TableEditorWords.Pending, WordsOf(table.EmptyStateControl));
            });
        }

        [Fact]
        public void A_theme_change_draws_every_table_again_including_one_in_a_body_not_open_now()
        {
            With(Dark, (window, view, shown) =>
            {
                using (TableView waiting = view.CreateTable(Piles))
                {
                    Control before = shown.EmptyStateControl;

                    view.ApplyTheme(Light);

                    foreach (TableView table in new[] { shown, waiting })
                    {
                        Assert.Equal(PackRegistry.ClayLight.Id, table.Editor.Colours.Name);
                        Assert.Equal(Light.Background, table.BackColor);
                        Assert.Equal(TableEditorColours.For(Light).Background, table.EmptyStateControl.BackColor);
                    }
                    // The empty state is made anew in the new colours, and the old one is gone.
                    Assert.NotSame(before, shown.EmptyStateControl);
                    Assert.True(before.IsDisposed);
                    Assert.True(shown.ShowsEmpty);

                    view.ApplyTheme(WindowTheme.Contrast());
                    Assert.True(waiting.Editor.Colours.IsContrast);
                }
            });
        }

        [Fact]
        public void A_caption_heads_the_grid_in_the_windows_colours_and_the_empty_state_stays_under_the_headers()
        {
            // R4 step 1 (#310): RebarX's Cage holds three zone tables, each under its heading.
            With(Light, (window, view, table) =>
            {
                Assert.Null(table.Caption);
                Assert.Null(table.CaptionControl);
                table.Caption = null;
                Assert.Null(table.CaptionControl);

                table.Caption = "Spiral";
                table.PerformLayout();
                Label caption = table.CaptionControl;
                Assert.Equal("Spiral", table.Caption);
                Assert.Equal(0, caption.Top);
                Assert.Equal(caption.Bottom + 1, table.Editor.Top); // the card's edge
                Assert.Equal((Light.Foreground, Light.Background), (caption.ForeColor, caption.BackColor));
                Assert.True(caption.Font.Bold);
                Assert.Equal(table.Editor.Top + table.Editor.ColumnHeadersHeight, table.EmptyStateControl.Top);
                Assert.Equal(table.ClientSize.Height - 12, table.EmptyStateControl.Bottom);

                view.ApplyTheme(Dark);
                Assert.Equal((Dark.Foreground, Dark.Background), (caption.ForeColor, caption.BackColor));
                float at96 = caption.Font.Size;
                ChangeDpi(window, 144);
                Assert.Equal(at96 * 1.5f, caption.Font.Size, 1);
                table.PerformLayout();
                Assert.Equal(caption.Bottom + 1, table.Editor.Top);

                // Cleared, the heading takes no room: the grid moves up to the top, and the height a page gives the table drops by
                // the heading's (Visible itself reads false on a window never shown, so it proves nothing here).
                Size wide = new Size(4000, 0);
                int headed = table.GetPreferredSize(wide).Height;
                table.Caption = "";
                Assert.Null(table.Caption);
                table.PerformLayout();
                Assert.Equal(1, table.Editor.Top);
                Assert.Equal(headed - caption.Height, table.GetPreferredSize(wide).Height);
            });
        }

        [Fact]
        public void A_tables_preferred_height_follows_its_rows_so_a_page_can_stack_tables()
        {
            // RebarX's Cage stacks three tables, each as high as its rows (the owner's fix, #310 -7881554240).
            With(Light, (window, view, table) =>
            {
                Size wide = new Size(4000, 0);
                int empty = table.GetPreferredSize(wide).Height;
                Assert.True(empty >= table.Editor.ColumnHeadersHeight + 96, "an empty table keeps room for its empty state");

                table.Bind(TwoPiles());
                int two = table.GetPreferredSize(wide).Height;
                int rows = table.Editor.Rows.GetRowsHeight(DataGridViewElementStates.Visible);
                Assert.True(rows > 0);
                // The card's edge above them; under them it lies on the last row's line (#1698).
                Assert.Equal(1 + table.Editor.ColumnHeadersHeight + rows + TableView.FrameHeight(table.Editor.BorderStyle), two);
                Assert.Equal(2, TableView.FrameHeight(BorderStyle.FixedSingle));
                Assert.Equal(0, TableView.FrameHeight(BorderStyle.None));

                table.Caption = "Spiral";
                Assert.Equal(two + table.CaptionControl.Height, table.GetPreferredSize(wide).Height);

                // Stacked as a page stacks it (RebarX's Cage): in an AutoSize row it takes that height, at the row's width.
                using (var stack = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, RowCount = 1, Width = 4000 })
                {
                    stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                    stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    TableView stacked = view.CreateTable(Piles);
                    stacked.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
                    stacked.AutoSize = true;
                    stacked.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                    stack.Controls.Add(stacked, 0, 0);
                    stacked.Bind(TwoPiles());
                    stack.PerformLayout();
                    Assert.Equal(stacked.GetPreferredSize(new Size(stacked.Width, 0)).Height, stacked.Height);
                    Assert.True(stacked.Height >= table.Editor.ColumnHeadersHeight + rows);
                }

                // Narrower than its columns: the horizontal scroll bar is counted too, and the edge under it.
                Assert.Equal(two + table.CaptionControl.Height + SystemInformation.HorizontalScrollBarHeight + 1,
                             table.GetPreferredSize(new Size(10, 0)).Height);
            });
        }

        [Fact]
        public void A_stacked_view_takes_the_height_a_recompute_gives_it()
        {
            // #1607's gate, architecture SHOULD-1: a derived value that follows something outside its table can widen its
            // column past the view (RecomputeDerived), which brings the grid's scroll bar into the view's height. A page that
            // stacks its tables, as RebarX's Cage does, gives the view that height, as it does after a read.
            With(Light, (window, view, table) =>
            {
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(500, 400) })
                {
                    var stack = new TableLayoutPanel
                    {
                        Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, RowCount = 1,
                    };
                    stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                    stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    form.Controls.Add(stack);
                    TableView stacked = view.CreateTable(Piles);
                    string outside = "1";
                    stacked.AddDerived(new DerivedColumn("Outside", "Length", rows => rows.Select(r => CellValue.FromText(outside)).ToList()));
                    stacked.AutoSize = true;
                    stacked.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                    stacked.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
                    stack.Controls.Add(stacked, 0, 0);
                    IntPtr made = form.Handle;
                    made = stacked.Handle;
                    made = stacked.Editor.Handle;
                    stacked.Bind(TwoPiles());
                    int narrow = stacked.Height;
                    Assert.Equal(stacked.GetPreferredSize(new Size(stacked.Width, 0)).Height, narrow);

                    outside = new string('W', 120);
                    stacked.RecomputeDerived();

                    Assert.True(stacked.GetPreferredSize(new Size(stacked.Width, 0)).Height > narrow, "the scroll bar joins the height");
                    Assert.Equal(stacked.GetPreferredSize(new Size(stacked.Width, 0)).Height, stacked.Height);
                }
            });
        }

        [Fact]
        public void A_dpi_change_lays_a_stacked_page_out_once_not_once_a_row()
        {
            // #987's gate, performance MUST-1: a DPI change sets every row's height, one RowHeightChanged each.
            With(Light, (window, view, table) =>
            {
                using (var stack = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, RowCount = 1, Width = 4000 })
                {
                    stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                    stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    table.Parent.Controls.Add(stack);
                    TableView stacked = view.CreateTable(Piles);
                    stacked.AutoSize = true;
                    stacked.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
                    stack.Controls.Add(stacked, 0, 0);
                    IntPtr made = stacked.Handle;
                    // Bind lays the page out itself (#987's gate, tests SHOULD-2): no PerformLayout here.
                    stacked.Bind(Read(Enumerable.Range(1, 40).Select(i => new[] { CellValue.FromText("P" + i), CellValue.FromNumber(i) }).ToArray()));
                    Assert.Equal(stacked.GetPreferredSize(new Size(stacked.Width, 0)).Height, stacked.Height);
                    Application.DoEvents();

                    int layouts = 0;
                    stack.Layout += (s, e) => layouts++;
                    int rowEvents = 0;
                    stacked.Editor.RowHeightChanged += (s, e) => rowEvents++;
                    int before = stacked.Height;
                    ChangeDpi(window, 144);
                    Application.DoEvents();

                    Assert.Equal(40, rowEvents);
                    Assert.InRange(layouts, 1, 6);
                    Assert.True(stacked.Height > before, "the rows grew at 144 DPI");
                    Assert.Equal(stacked.GetPreferredSize(new Size(stacked.Width, 0)).Height, stacked.Height);
                }
            });
        }

        [Fact]
        public void Rows_that_grow_outside_a_dpi_change_lay_the_page_out_once_after_them()
        {
            // #987's gate round 2, tests SHOULD-1: the grid sizing its rows once shown raises one RowHeightChanged a row;
            // the page is laid out once, posted after them, not once a row and not never.
            With(Light, (window, view, table) =>
            {
                using (var stack = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, RowCount = 1, Width = 4000 })
                {
                    stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                    stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    table.Parent.Controls.Add(stack);
                    TableView stacked = view.CreateTable(Piles);
                    stacked.AutoSize = true;
                    stacked.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
                    stack.Controls.Add(stacked, 0, 0);
                    IntPtr made = stacked.Handle;
                    stacked.Bind(Read(Enumerable.Range(1, 40).Select(i => new[] { CellValue.FromText("P" + i), CellValue.FromNumber(i) }).ToArray()));
                    Application.DoEvents();

                    int layouts = 0;
                    stack.Layout += (s, e) => layouts++;
                    int rowEvents = 0;
                    stacked.Editor.RowHeightChanged += (s, e) => rowEvents++;
                    int before = stacked.Height;
                    foreach (DataGridViewRow row in stacked.Editor.Rows)
                        row.Height += 10;

                    Assert.Equal(40, rowEvents);
                    Assert.Equal(0, layouts); // posted, not laid out once a row while the rows change
                    Application.DoEvents();

                    Assert.InRange(layouts, 1, 3);
                    Assert.True(stacked.Height > before, "the page gave the table its grown rows");
                    Assert.Equal(stacked.GetPreferredSize(new Size(stacked.Width, 0)).Height, stacked.Height);
                }
            });
        }

        [Fact]
        public void A_dpi_change_sizes_every_table_again()
        {
            With(Light, (window, view, table) =>
            {
                float wordsAt96 = table.EmptyStateControl.Font.Size;
                float gridAt96 = table.Editor.Font.Size;

                ChangeDpi(window, 144);

                Assert.Equal(wordsAt96 * 1.5f, table.EmptyStateControl.Font.Size, 1);
                Assert.Equal(DpiScale.ToPixels((int)gridAt96, 144), table.Editor.Font.Size, 1);
                Assert.Equal(table.Editor.Top + table.Editor.ColumnHeadersHeight, table.EmptyStateControl.Top);

                // A table made after the change takes the window's DPI at once.
                using (TableView later = view.CreateTable(Piles))
                    Assert.Equal(table.EmptyStateControl.Font.Size, later.EmptyStateControl.Font.Size, 1);
            });
        }

        [Fact]
        public void A_disposed_table_is_dropped_and_the_view_disposes_the_ones_left()
        {
            TableView left;
            using (var window = new TestWindow())
            {
                var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi());
                TableView gone = view.CreateTable(Piles);
                left = view.CreateTable(Piles);
                gone.Dispose();
                Assert.DoesNotContain(gone, view.Tables);
                Assert.Contains(left, view.Tables);

                view.ApplyTheme(Dark);
                view.Dispose();

                Assert.True(left.IsDisposed);
                Assert.Empty(view.Tables);
                Assert.Throws<ObjectDisposedException>(() => view.CreateTable(Piles));
            }
        }

        [Fact]
        public void The_view_refuses_no_schema_and_gives_the_host_s_native_look_to_the_grid()
        {
            With(Dark, (window, view, table) =>
            {
                Assert.Throws<ArgumentNullException>(() => view.CreateTable(null));
                Assert.IsType<FakeControlThemeApi>(table.Editor.ThemeApi);
            });
        }

        private static string WordsOf(Control empty) =>
            Descendants(empty).OfType<System.Windows.Forms.Label>().Single().Text;

        private static System.Collections.Generic.IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }

        private const int WM_DPICHANGED = 0x02E0;

        private static void ChangeDpi(TestWindow window, int dpi)
        {
            IntPtr rect = Marshal.AllocHGlobal(16);
            try
            {
                Marshal.WriteInt32(rect, 0, 0);
                Marshal.WriteInt32(rect, 4, 0);
                Marshal.WriteInt32(rect, 8, 900);
                Marshal.WriteInt32(rect, 12, 600);
                var m = Message.Create(window.Handle, WM_DPICHANGED, new IntPtr((dpi << 16) | dpi), rect);
                window.Send(ref m);
            }
            finally
            {
                Marshal.FreeHGlobal(rect);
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

        [Theory]
        [InlineData(false, 1.234, 1234)]
        [InlineData(true, 1234, 1.234)]
        public void Table_numbers_follow_the_host_unless_it_uses_system_separators(bool system, double comma, double dot)
        {
            var windows = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
            windows.NumberGroupSizes = new[] { 3, 2 };
            var format = TableNumberFormat.From(system, ",", ".", windows);
            Assert.True(TypedNumber.TryRead("1,234", format, out double first));
            Assert.Equal(comma, first);
            Assert.True(TypedNumber.TryRead("1.234", format, out double second));
            Assert.Equal(dot, second);
            Assert.Equal(new[] { 3, 2 }, format.NumberGroupSizes);
            Assert.Equal(".", windows.NumberDecimalSeparator);
            Assert.Equal(",", windows.NumberGroupSeparator);
            if (system) Assert.Same(windows, format);
        }

        [Theory]
        [InlineData(".", ".")]
        [InlineData("", ".")]
        [InlineData(",", "")]
        public void Table_numbers_reject_unusable_separators(string point, string group)
        {
            var windows = CultureInfo.InvariantCulture.NumberFormat;
            Assert.Same(windows, TableNumberFormat.From(false, point, group, windows));
        }

        [Fact]
        public void Tables_refresh_together_on_activation_and_keep_the_last_successful_read()
        {
            using var window = new TestWindow();
            using var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi());
            int reads = 0;
            NumberFormatInfo answer = null;
            view.TableNumbers = new TableNumberFormat(() =>
            {
                reads++;
                return answer ?? throw new COMException();
            });
            var table = view.CreateTable(Piles);
            Assert.Same(CultureInfo.CurrentCulture.NumberFormat, table.NumberFormat);
            answer = CultureInfo.GetCultureInfo("de-DE").NumberFormat;
            window.RaiseActivated();
            Assert.Same(answer, table.Editor.NumberFormat);
            var later = view.CreateTable(Piles);
            Assert.Same(answer, later.NumberFormat);
            Assert.Equal(2, reads);
            answer = null;
            window.RaiseActivated();
            Assert.Same(CultureInfo.GetCultureInfo("de-DE").NumberFormat, table.NumberFormat);
            answer = CultureInfo.InvariantCulture.NumberFormat;
            window.RaiseActivated();
            Assert.Same(answer, table.NumberFormat);
            Assert.Same(answer, later.NumberFormat);
            Assert.Equal(4, reads);
        }

        private static readonly NumberFormatInfo English = CultureInfo.InvariantCulture.NumberFormat;
        private static readonly NumberFormatInfo German = CultureInfo.GetCultureInfo("de-DE").NumberFormat;

        // Two piles under English signs, a cell of A-01's Length open with a text typed in it, and then the user comes back
        // from Excel, whose signs are now German.
        private static void WithSignsChangedWhileTyping(string text, Action<TableView, TableEditor> act, Action<TableEditor> beforeExcel = null, double held = 12) =>
            With(Light, (window, view, table) =>
            {
                NumberFormatInfo excel = English;
                view.TableNumbers = new TableNumberFormat(() => excel);
                window.RaiseActivated();
                table.Bind(Read(new[] { CellValue.FromText("A-01"), CellValue.FromNumber(held) },
                                new[] { CellValue.FromText("A-02"), CellValue.FromNumber(7.5) }));
                TableEditor editor = table.Editor;
                editor.CurrentCell = editor.Rows[0].Cells["Length"];
                Assert.True(editor.BeginEdit(true));
                editor.EditingControl.Text = text;
                editor.NotifyCurrentCellDirty(true);
                beforeExcel?.Invoke(editor);
                excel = German;
                window.RaiseActivated();
                act(table, editor);
            });

        // Whether the cursor left the cell being typed in, as Tab leaves it: false where the check kept it.
        private static bool LeavesTheCell(TableEditor editor)
        {
            try { editor.CurrentCell = editor.Rows[1].Cells["Length"]; }
            catch (InvalidOperationException) { }
            return editor.CurrentCell.RowIndex == 1;
        }

        [Theory]
        [InlineData("1.234", 1.234, "1,234", false)]
        [InlineData("1,234.5", 1234.5, "1.234,5", false)]
        [InlineData("1.234", 1.234, "1,234", true)]
        public void A_number_being_typed_when_Excel_s_signs_change_is_read_with_the_signs_it_was_typed_in(string text, double number, string shown, bool read)
        {
            WithSignsChangedWhileTyping(text, (table, editor) =>
            {
                // A read that comes meanwhile opens the cell again with the text typed.
                if (read) table.Bind(TwoPiles());
                Application.DoEvents();
                Assert.Equal(text, editor.EditingControl.Text);

                Assert.True(LeavesTheCell(editor));
                Assert.Equal(CellValue.FromNumber(number), editor.EditorRows[0]["Length"]);

                // The cell is closed: the table takes Excel's new signs, and shows every number with them.
                Application.DoEvents();
                Assert.Same(German, table.NumberFormat);
                Assert.Equal(shown, editor.Rows[0].Cells["Length"].FormattedValue);
                Assert.Equal(read ? "14" : "7,5", editor.Rows[1].Cells["Length"].FormattedValue);
            });
        }

        [Fact]
        public void Excel_signs_at_paste_apply_in_an_open_cell_and_typing_keeps_the_opening_signs()
        {
            WithSignsChangedWhileTyping("9.87", (table, editor) =>
            {
                var box = Assert.IsAssignableFrom<TextBox>(editor.EditingControl);
                box.SelectAll();
                Assert.True(editor.PasteFromClipboard(() => "1,234"));
                Assert.Equal("1.234", box.Text);
                Assert.True(LeavesTheCell(editor));
                Assert.Equal(CellValue.FromNumber(1.234), editor.EditorRows[0]["Length"]);
            });
        }

        [Fact]
        public void A_number_the_new_signs_refuse_in_an_open_cell_says_why_and_leaves_the_text()
        {
            WithSignsChangedWhileTyping("9.87", (table, editor) =>
            {
                var refused = new System.Collections.Generic.List<string>();
                editor.PasteRefused += (s, e) => refused.Add(e.Message);
                Assert.False(editor.PasteFromClipboard(() => "1.23"));
                Assert.Equal("9.87", editor.EditingControl.Text);
                Assert.Equal("'Length' needs a number, not the text '1.23'.", Assert.Single(refused));
                Assert.Equal("Error: " + refused[0], editor.Rows[0].Cells["Length"].ErrorText);

                // A paste that works takes the words away.
                ((TextBox)editor.EditingControl).SelectAll();
                Assert.True(editor.PasteFromClipboard(() => "1,5"));
                Assert.Equal("1.5", editor.EditingControl.Text);
                Assert.Equal(string.Empty, editor.Rows[0].Cells["Length"].ErrorText);
            });
        }

        [Theory]
        [InlineData("5\t6\r\n7\t8\r\n", "5\t6", false)]
        [InlineData("5\r\n7\r\n", "5", true)]
        public void Cells_pasted_into_an_open_one_are_never_dropped_unseen(string copied, string text, bool leaves)
        {
            WithSignsChangedWhileTyping("9.87", (table, editor) =>
            {
                var box = (TextBox)editor.EditingControl;
                box.SelectAll();
                Assert.True(editor.PasteFromClipboard(() => copied));
                Assert.Equal(text, box.Text);
                Assert.Equal(leaves, LeavesTheCell(editor));
            });
        }

        [Fact]
        public void A_number_typed_back_after_Excel_s_signs_change_is_no_edit()
        {
            WithSignsChangedWhileTyping("1.234", (table, editor) =>
            {
                int edits = 0;
                editor.CellEdited += (s, e) => edits++;
                Assert.True(LeavesTheCell(editor));
                Assert.Equal(CellValue.FromNumber(1.234), editor.EditorRows[0]["Length"]);
                Assert.Equal(0, edits);
            }, held: 1.234);
        }

        [Fact]
        public void A_number_the_check_refused_is_still_refused_after_Excel_s_signs_change()
        {
            WithSignsChangedWhileTyping("1,23", (table, editor) =>
            {
                Assert.False(LeavesTheCell(editor));
                Assert.Equal(CellValue.FromNumber(12), editor.EditorRows[0]["Length"]);

                // Escape closes the cell, and the next number is typed with the new signs.
                editor.CancelEdit();
                Assert.True(editor.EndEdit());
                Application.DoEvents();
                Assert.Same(German, table.NumberFormat);
                Assert.True(editor.BeginEdit(true));
                editor.EditingControl.Text = "1,23";
                editor.NotifyCurrentCellDirty(true);
                Assert.True(LeavesTheCell(editor));
                Assert.Equal(CellValue.FromNumber(1.23), editor.EditorRows[0]["Length"]);
            }, editor => Assert.False(LeavesTheCell(editor)));
        }

        [Fact]
        public void Signs_put_back_before_the_cell_closes_leave_the_table_as_it_was()
        {
            WithSignsChangedWhileTyping("1.234", (table, editor) =>
            {
                table.NumberFormat = English;
                Assert.True(LeavesTheCell(editor));
                Application.DoEvents();
                Assert.Equal("1.234", editor.Rows[0].Cells["Length"].FormattedValue);
            });
        }

        [Fact]
        public void Coming_back_with_the_same_signs_keeps_a_column_as_wide_as_the_user_made_it()
        {
            With(Light, (window, view, table) =>
            {
                table.NumberFormat = English;
                table.Bind(TwoPiles());
                DataGridViewColumn pile = table.Editor.Columns["Pile"];
                int fitted = pile.Width;
                pile.Width = fitted + 40;

                table.NumberFormat = (NumberFormatInfo)English.Clone();
                Assert.Equal(fitted + 40, pile.Width);
                table.NumberFormat = German;
                Assert.Equal(fitted, pile.Width);
            });
        }

        [Fact]
        public void New_signs_reach_the_warning_that_quotes_a_cell_s_number()
        {
            With(Light, (window, view, table) =>
            {
                table.NumberFormat = English;
                table.SetList("Length", new[] { "16" }, v => v + " is not one of the sizes.");
                table.Bind(Read(new[] { CellValue.FromText("A-01"), CellValue.FromNumber(9.5) }));
                DataGridViewCell cell = table.Editor.Rows[0].Cells["Length"];
                Assert.Contains("9.5 is not one of the sizes.", cell.ErrorText);

                table.NumberFormat = German;
                Assert.Contains("9,5 is not one of the sizes.", cell.ErrorText);
            });
        }

        [Fact]
        public void New_signs_leave_room_for_a_whole_number()
        {
            With(Light, (window, view, _) =>
            {
                TableView table = view.CreateTable(new TableSchema("piles", "Piles", new string[0], new[]
                {
                    new ColumnSpec("Load", ColumnType.Number, false, numberFormat: "#,##0"),
                }, new TableSheetLayout("Piles")));
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(800, 400) })
                {
                    form.Controls.Add(table);
                    IntPtr made = form.Handle, grid = table.Editor.Handle;
                    table.NumberFormat = English;
                    var store = new InMemoryTableStore(TextHasher.Instance);
                    store.Add("piles", "Piles", TableSheetLayout.HeaderRow, new[] { "Load" }, new[] { new[] { CellValue.FromNumber(1234567890123) } });
                    table.Bind(store.Read(table.Editor.Schema).Snapshot);
                    DataGridViewCell cell = table.Editor.Rows[0].Cells["Load"];

                    // A no-break space, as in France, is wider than a comma.
                    table.NumberFormat = new NumberFormatInfo { NumberGroupSeparator = "\u00A0" };
                    Assert.InRange(cell.PreferredSize.Width, 1, cell.OwningColumn.MinimumWidth);
                }
            });
        }

        // A real hidden owner, never shown, as WindowPartsTests' window.
        private sealed class TestWindow : ShellWindow
        {
            public void RaiseActivated() => OnActivated(EventArgs.Empty);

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

            public void Send(ref Message m) => WndProc(ref m);
        }
    }
}
