using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.ui;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// Each table editor scenario opens the state it names (W-S7 1c, #147), checked without showing a window: the step a
    /// scenario runs once shown is the capture's to picture. Every check listens for DataError, so Windows' modal box is
    /// never raised (#898).
    /// </summary>
    public class TableEditorScenarioTests
    {
        private static readonly string[] States =
        {
            "Piles, normal list",
            "Piles, × at rest, under the pointer and pressed",
            "Piles, 200 rows scrolled",
            "Piles, empty table",
            "Piles, loading",
            "Longitudinal zones, From and To derived",
            "Pile types, italic Cover and Pile count",
            "Settings, one row",
            "Settings, a choice cell current",
            "Piles, a cell being edited",
            "Piles, value refused at stage 1",
            "Piles, row menu open",
            "Piles, focus on a delete x",
            "Piles, cells selected, focus on a cell",
            "Settings, choice list open",
            "Piles, paste past the last row",
            "Piles, an Arabic pile mark",
            "Piles, edits waiting for Excel",
            "Piles, a waiting cell and an added row selected",
            "Piles, findings and Excel's refusals",
        };

        [Fact]
        public void The_catalogue_holds_each_state_in_both_packs_and_two_under_contrast()
        {
            List<string> ids = ScenarioCatalog.All.Where(s => s.Surface == TableEditorScenarios.Surface).Select(s => s.State).ToList();

            var expected = States.SelectMany(s => new[] { s + ", clay-light", s + ", clay-dark" })
                                 .Concat(new[] { "Piles, × at rest, under the pointer and pressed, contrast", "Settings, one row, contrast" });
            Assert.Equal(expected.OrderBy(s => s, StringComparer.Ordinal), ids.OrderBy(s => s, StringComparer.Ordinal));
        }

        [Fact]
        public void The_sizes_are_the_pages_floor_and_a_new_windows_page_at_its_shortest_height_and_fit_a_1080p_screen()
        {
            IReadOnlyList<ScenarioSize> sizes = TableEditorScenarios.Sizes();

            Assert.Equal(new[] { "320x315", "720x315" }, sizes.Select(s => s.Name));
            Assert.All(sizes, s => Assert.True(s.LogicalSize.Value.Width * 2 <= 1920 && s.LogicalSize.Value.Height * 2 <= 1080,
                                               s.Name + " does not fit a 1080p screen at 200 %."));
        }

        [Fact]
        public void Every_state_draws_in_its_themes_colours_with_no_data_error()
        {
            foreach (Scenario scenario in ScenarioCatalog.All.Where(s => s.Surface == TableEditorScenarios.Surface))
            {
                Open(scenario, (host, editor) =>
                {
                    string theme = scenario.State.Substring(scenario.State.LastIndexOf(", ", StringComparison.Ordinal) + 2);
                    Assert.Equal(theme == "contrast" ? "contrast" : theme.Replace('-', '.'), editor.Colours.Name);
                    Assert.Equal(theme == "clay-dark", editor.Colours.Dark);
                    Assert.Equal(editor.Colours.Background, host.BackColor);
                    Assert.NotNull(editor.ThemeApi);
                    Assert.True(scenario.Markers(host).Count >= 2, scenario.Id + ": a state marks the grid and at least one part.");
                });
            }
        }

        [Fact]
        public void The_empty_the_loading_and_the_scrolled_states_hold_their_rows()
        {
            Open(Find("Piles, empty table, clay-light"), (host, editor) =>
            {
                Assert.Empty(editor.EditorRows);
                Assert.False(editor.IsLoading);
            });
            Open(Find("Piles, loading, clay-dark"), (host, editor) =>
            {
                Assert.Empty(editor.EditorRows);
                Assert.True(editor.IsLoading);
                Assert.Equal(ScrollBars.None, editor.ScrollBars);
            });
            Open(Find("Piles, 200 rows scrolled, clay-light"), (host, editor) => Assert.Equal(200, editor.EditorRows.Count));
            Open(Find("Piles, normal list, clay-light"), (host, editor) =>
            {
                Assert.Equal(new[] { "A-01", "A-02", "A-03", "B-01", "B-02" }, editor.EditorRows.Select(r => r.Key));
                DataGridViewColumn delete = editor.DeleteColumn;
                Assert.True(delete.Frozen);
                Assert.Equal(editor.Columns["Pile"].DisplayIndex + 1, delete.DisplayIndex);
            });
        }

        [Fact]
        public void The_derived_zones_run_down_the_cage()
        {
            Open(Find("Longitudinal zones, From and To derived, clay-light"), (host, editor) =>
            {
                // One From–to column after Length (#1377 Q1 A), the header RebarXDerived.SpanHeader gives it.
                int span = editor.Columns["From\u2013to"].Index;
                Assert.Equal(editor.Columns["Length"].Index + 1, span);
                Assert.True(editor.Columns[span].ReadOnly);
                // P1's zones: 10000 from the top, then 8000 below it.
                Assert.Equal(new[] { "0\u201310000", "10000\u201318000", "0\u20138000", "8000\u201314000", "0\u201310000" }, Shown(editor, span));
            });
        }

        [Fact]
        public void A_blank_cover_and_pile_count_show_their_fallbacks()
        {
            Open(Find("Pile types, italic Cover and Pile count, clay-dark"), (host, editor) =>
            {
                int cover = editor.Columns["Cover"].Index, count = editor.Columns["Pile count"].Index;
                string settingsCover = editor.Shown(RebarXTables.StartingSettingsRow()["Cover"], null);
                Assert.Equal(new[] { settingsCover, settingsCover, "100" }, Shown(editor, cover));
                // P1 has A-01 and A-02, P2 A-03 and B-01, P3 B-02.
                Assert.Equal(new[] { "2", "2", "1" }, Shown(editor, count));
            });
        }

        [Fact]
        public void Settings_has_one_row_no_row_header_and_its_delete_last()
        {
            Open(Find("Settings, one row, clay-light"), (host, editor) =>
            {
                Assert.Single(editor.EditorRows);
                Assert.False(editor.RowHeadersVisible);
                DataGridViewColumn delete = editor.DeleteColumn;
                Assert.Equal(editor.Columns.Count - 1, delete.DisplayIndex);
                Assert.False(delete.Frozen);
                Assert.IsType<DataGridViewComboBoxColumn>(editor.Columns["Ring distribution"]);
            });
        }

        /// <summary>
        /// The capture puts a part's marker on that part, never on the whole grid. A grid that is never shown lays out no
        /// displayed cell (DataGridView counts displayed columns only while visible), so whether each part is in view is the
        /// pictures' check (check_table.py and the marker sheet), not this one. A state's step runs first, as the capture
        /// runs it, unless it opens a window of its own (<see cref="OwnWindow"/>).
        /// </summary>
        [Fact]
        public void The_capture_places_each_parts_marker_on_its_area()
        {
            foreach (Scenario scenario in ScenarioCatalog.All.Where(s => s.Surface == TableEditorScenarios.Surface))
            {
                Open(scenario, step: !OwnWindow(scenario), check: (host, editor) =>
                {
                    List<Marker> parts = scenario.Markers(host).Where(m => m.Area != null).ToList();
                    Assert.NotEmpty(parts);
                    foreach (Marker marker in parts)
                        Assert.Equal(editor.RectangleToScreen(marker.Area()), CaptureRun.Place(marker));
                    Marker whole = scenario.Markers(host).Single(m => m.Area == null);
                    Assert.Same(editor, whole.Control);
                });
            }
        }

        [Fact]
        public void A_data_error_is_kept_and_never_thrown_and_the_state_does_not_settle()
        {
            Sta.Run(() =>
            {
                var editor = new ErringEditor();
                using (var host = new TableEditorHost(WindowTheme.From(Oxygen.Tokens.PackRegistry.ClayLight), editor))
                {
                    host.RunStep();
                    Assert.True(host.Ready);

                    DataGridViewDataErrorEventArgs raised = editor.Raise();

                    Assert.False(raised.ThrowException, "The host must turn the grid's throw off.");
                    Assert.Single(host.DataErrors);
                    Assert.Contains("a broken cell", host.DataErrors[0]);
                    Assert.False(host.Ready, "A state with a DataError must not settle.");
                }
            });
        }

        /// <summary>An editor that raises a DataError as a broken cell would, through the grid's own path.</summary>
        private sealed class ErringEditor : TableEditor
        {
            public ErringEditor() : base(RebarXTables.Piles, TableEditorColours.From(Oxygen.Tokens.PackRegistry.ClayLight))
            {
            }

            /// <summary>Raises it as the grid does and gives back the event, whose ThrowException the grid reads next.</summary>
            public DataGridViewDataErrorEventArgs Raise()
            {
                var e = new DataGridViewDataErrorEventArgs(
                    new FormatException("a broken cell"), 0, 0, DataGridViewDataErrorContexts.Display);
                OnDataError(true, e);
                return e;
            }
        }

        /// <summary>
        /// The input states' steps, run on a window never shown (W-S7 part 2): the editor open, the refusal and its glyph,
        /// the paste's added row and the Arabic mark. The row menu and the open choice list are windows of their own, so their
        /// steps are run only by the capture, on its own desktop; how each looks is the pictures' check.
        /// </summary>
        [Fact]
        public void The_input_states_reach_what_they_name()
        {
            Step(Find("Piles, a cell being edited, clay-light"), (host, editor) =>
            {
                Assert.True(editor.IsCurrentCellInEditMode);
                Assert.Equal("Easting", editor.Columns[editor.CurrentCell.ColumnIndex].Name);
            });
            Step(Find("Piles, value refused at stage 1, clay-dark"), (host, editor) =>
            {
                Assert.True(host.Ready);
                Assert.Equal("Error: 'Easting' needs a number, not the text '512 343.80'.", editor.Rows[1].Cells["Easting"].ErrorText);
                Assert.Equal(editor.Rows[1].Cells["Easting"].ErrorText, editor.Rows[1].ErrorText);
            });
            Step(Find("Piles, paste past the last row, clay-light"), (host, editor) =>
            {
                Assert.True(host.Ready);
                Assert.Equal(new[] { "A-01", "A-02", "A-03", "B-01", "B-02", "" }, editor.EditorRows.Select(r => r.Key));
                Assert.True(editor.EditorRows[5].IsNew);
                Assert.Equal("B-03", editor.EditorRows[5]["Pile"].ToString());
            });
            Step(Find("Piles, an Arabic pile mark, clay-dark"), (host, editor) =>
            {
                Assert.True(host.Ready);
                Assert.Equal(TableEditorSamples.ArabicMark, editor.EditorRows[5].Key);
                Assert.Contains(TableEditorSamples.ArabicEasting, editor.Rows[5].Cells["Easting"].ErrorText);
            });
            Step(Find("Piles, focus on a delete x, clay-light"), (host, editor) =>
                Assert.Equal(editor.DeleteColumn.Index, editor.CurrentCell.ColumnIndex));
        }

        [Fact]
        public void The_answer_states_reach_what_they_name()
        {
            Step(Find("Piles, edits waiting for Excel, clay-light"), (host, editor) =>
            {
                Assert.True(host.Ready);
                Assert.Equal("Waiting for Excel", editor.Rows[1].Cells["Easting"].ToolTipText);
                Assert.True(editor.Rows[2].ReadOnly, "A row waiting to be deleted takes no edit.");
                Assert.Equal(6, editor.EditorRows.Count);
                Assert.Equal("B-03", editor.EditorRows[5]["Pile"].ToString());
            });
            Step(Find("Piles, a waiting cell and an added row selected, clay-dark"), (host, editor) =>
            {
                // Not Ready: its end waits on focus, which a hidden check never takes (as "a cell being edited").
                Assert.Equal("Easting", editor.Columns[editor.CurrentCell.ColumnIndex].Name);
                Assert.Equal(1, editor.CurrentCell.RowIndex);
                Assert.True(editor.Rows[5].Cells["Pile"].Selected);
                Assert.Equal("Waiting for Excel", editor.Rows[1].Cells["Easting"].ToolTipText);
            });
            Step(Find("Piles, findings and Excel's refusals, clay-light"), (host, editor) =>
            {
                Assert.True(host.Ready);
                Assert.Equal("Warning: The toe is above the cut-off of the next pile.", editor.Rows[0].Cells["Toe"].ErrorText);
                Assert.Equal("Error: Excel holds another value: it was changed by hand.", editor.Rows[1].Cells["Easting"].ErrorText);
                Assert.Equal("Error: Excel refused the delete: the sheet is protected.", editor.Rows[3].ErrorText);
            });
        }

        /// <summary>Opens a scenario's window without showing it, runs its step as showing it would, and checks it.</summary>
        private static void Step(Scenario scenario, Action<TableEditorHost, TableEditor> check)
        {
            Sta.Run(() =>
            {
                using (var host = (TableEditorHost)scenario.Open())
                {
                    IntPtr unused = host.Handle;
                    host.RunStep();
                    Assert.False(host.Visible, "The check shows no window.");
                    Assert.Empty(host.DataErrors);
                    check(host, host.Editor);
                }
            });
        }

        [Theory]
        [InlineData("clay-dark", false)]
        [InlineData("clay-light", true)]
        public void The_current_choice_cell_s_closed_box_takes_the_theme_s_face(string theme, bool whiteFace)
        {
            // #974's pictures: the closed box on the current choice cell is the grid's own painting, which Windows' light
            // combo theme drew white in the dark pack too; the cell now draws it in Windows' dark field face there.
            Open(Find("Settings, a choice cell current, " + theme), (host, editor) =>
            {
                using (var picture = new Bitmap(480, 320))
                {
                    editor.DrawToBitmap(picture, new Rectangle(0, 0, 480, 320));
                    int top = editor.ColumnHeadersHeight, bottom = Math.Min(320, top + editor.Rows[0].Height);
                    int white = 0;
                    for (int y = top; y < bottom; y++)
                        for (int x = 0; x < 480; x++)
                            if (picture.GetPixel(x, y).ToArgb() == Color.White.ToArgb()) white++;
                    // A white face fills most of the box, some thousands of pixels; a dark one leaves only its text's cores.
                    if (whiteFace) Assert.True(white >= 1500, $"The light pack's box has no white face: {white} white pixel(s).");
                    else Assert.True(white < 600, $"The dark pack's box is drawn white: {white} white pixel(s).");
                }
            }, step: true);
        }

        [Fact]
        public void The_dark_closed_box_shows_its_face_its_text_and_its_arrow_and_only_on_the_current_cell()
        {
            // #1014's tests review: "not white" alone lets the text, the face or the arrow go missing. Each is checked here
            // against Windows' dark field theme itself, and a choice cell that is not current keeps its text only.
            Open(Find("Settings, a choice cell current, clay-dark"), (host, editor) =>
            {
                var theme = new System.Windows.Forms.VisualStyles.VisualStyleRenderer("DarkMode_CFD::Combobox", 5, 1);
                Color text = theme.GetColor(System.Windows.Forms.VisualStyles.ColorProperty.TextColor);
                using (Bitmap picture = Drawn(editor))
                {
                    Rectangle cell = CellBox(editor, "Ring distribution"), box = Box(editor, "Ring distribution");
                    Color face = picture.GetPixel(box.Left + 2, box.Top + box.Height / 2);
                    Assert.NotEqual(editor.Colours.Background.ToArgb(), face.ToArgb());
                    Assert.True(face.GetBrightness() < 0.4f, $"The face is not dark: {face}.");
                    int arrowWidth = SystemInformation.HorizontalScrollBarThumbWidth;
                    var arrow = new Rectangle(box.Right - arrowWidth - 1, box.Top + 2, arrowWidth, box.Height - 4);
                    var words = new Rectangle(box.Left + 2, box.Top + 2, arrow.Left - box.Left - 4, box.Height - 4);
                    Assert.True(Count(picture, words, c => c.ToArgb() == text.ToArgb()) >= 20, "The box shows no text in the theme's colour.");
                    // Inside the arrow's box, clear of the box's edge, which is lighter than the face too.
                    Assert.True(Count(picture, Rectangle.Inflate(arrow, -3, -3), c => c.GetBrightness() - face.GetBrightness() > 0.3f) >= 5,
                                "The box shows no arrow.");
                    Assert.True(Count(picture, box, c => c.ToArgb() == face.ToArgb()) * 2 > box.Width * box.Height, "The face does not fill the box.");
                    // The box stands off the cell's edges, where Windows lays its editor out (#1698).
                    Assert.Equal(5, box.Left - cell.Left);
                    foreach (int x in new[] { cell.Left + 2, cell.Right - 3 })
                        Assert.NotEqual(face.ToArgb(), picture.GetPixel(x, box.Top + box.Height / 2).ToArgb());

                    Rectangle other = CellBox(editor, "Spiral end turns");
                    Assert.True(Count(picture, other, c => c.ToArgb() == face.ToArgb()) * 10 < other.Width * other.Height,
                                "A choice cell that is not current is drawn as a box.");
                }
            }, step: true);
        }

        [Fact]
        public void The_dark_closed_box_lines_a_number_up_right_and_keeps_its_glyph()
        {
            Open(Find("Settings, a choice cell current, clay-dark"), (host, editor) =>
            {
                Rectangle box = Box(editor, "Ring distribution");
                DataGridViewCell cell = editor.CurrentCell;
                cell.Value = CellValue.FromNumber(40);
                using (Bitmap number = Drawn(editor))
                {
                    var half = new Rectangle(box.Left + 2, box.Top + 2, box.Width / 2 - 2, box.Height - 4);
                    Color face = number.GetPixel(box.Left + 2, box.Top + box.Height / 2);
                    Assert.Equal(0, Count(number, half, c => Math.Abs(c.GetBrightness() - face.GetBrightness()) > 0.3f));
                }

                using (Bitmap before = Drawn(editor))
                {
                    cell.ErrorText = "Error: refused.";
                    Rectangle glyph = cell.ErrorIconBounds;
                    glyph.Offset(CellBox(editor, "Ring distribution").Location);
                    using (Bitmap after = Drawn(editor))
                    {
                        int changed = 0;
                        for (int y = Math.Max(0, glyph.Top); y < Math.Min(after.Height, glyph.Bottom); y++)
                            for (int x = Math.Max(0, glyph.Left); x < Math.Min(after.Width, glyph.Right); x++)
                                if (before.GetPixel(x, y) != after.GetPixel(x, y)) changed++;
                        Assert.True(!glyph.IsEmpty && changed >= 20, $"The dark box drew no glyph where its tooltip is: {changed} pixel(s) changed in {glyph}.");
                    }
                }
            }, step: true);
        }

        /// <summary>The closed box of a cell of the first row: the cell within its padding (#1698).</summary>
        private static Rectangle Box(TableEditor editor, string column)
        {
            Rectangle cell = CellBox(editor, column);
            Padding padding = editor.Rows[0].Cells[column].InheritedStyle.Padding;
            return new Rectangle(cell.Left + padding.Left, cell.Top, cell.Width - padding.Horizontal, cell.Height);
        }

        /// <summary>A cell of the first row, as the grid lays it out, within its borders.</summary>
        private static Rectangle CellBox(TableEditor editor, string column)
        {
            // A window never shown lays out no displayed cells: the cell is found from the sizes, from the first column shown.
            int index = editor.Columns[column].Index;
            int first = Math.Max(0, editor.FirstDisplayedScrollingColumnIndex);
            Assert.True(index >= first, column + " is scrolled out of view.");
            int left = (editor.RowHeadersVisible ? editor.RowHeadersWidth : 0) - editor.FirstDisplayedScrollingColumnHiddenWidth;
            for (int i = first; i < index; i++)
                if (editor.Columns[i].Visible) left += editor.Columns[i].Width;
            return new Rectangle(left, editor.ColumnHeadersHeight, editor.Columns[index].Width - 1, editor.Rows[0].Height - 1);
        }

        private static Bitmap Drawn(TableEditor editor)
        {
            var picture = new Bitmap(editor.Width, editor.Height);
            editor.DrawToBitmap(picture, new Rectangle(Point.Empty, editor.Size));
            return picture;
        }

        private static int Count(Bitmap picture, Rectangle area, Func<Color, bool> match)
        {
            int count = 0;
            for (int y = Math.Max(0, area.Top); y < Math.Min(picture.Height, area.Bottom); y++)
                for (int x = Math.Max(0, area.Left); x < Math.Min(picture.Width, area.Right); x++)
                    if (match(picture.GetPixel(x, y))) count++;
            return count;
        }

        private static Scenario Find(string state) =>
            ScenarioCatalog.All.Single(s => s.Id == TableEditorScenarios.Surface + " / " + state);

        /// <summary>The states whose step opens a window of its own, the row menu or the choice list: only the capture runs them.</summary>
        private static bool OwnWindow(Scenario scenario) =>
            scenario.State.Contains("row menu open") || scenario.State.Contains("choice list open");

        /// <summary>Opens a scenario's window without showing it, runs its step if asked, draws the grid off the screen, and checks it.</summary>
        private static void Open(Scenario scenario, Action<TableEditorHost, TableEditor> check, bool step = false)
        {
            Sta.Run(() =>
            {
                using (var host = (TableEditorHost)scenario.Open())
                using (var picture = new Bitmap(480, 320))
                {
                    host.ClientSize = new Size(480, 320);
                    if (step)
                    {
                        IntPtr unused = host.Handle;
                        host.RunStep();
                    }
                    host.Editor.DrawToBitmap(picture, new Rectangle(0, 0, 480, 320));

                    Assert.False(host.Visible, "The check shows no window.");
                    Assert.Empty(host.DataErrors);
                    check(host, host.Editor);
                }
            });
        }

        /// <summary>A column's values as the cells show them; which are italic is Platform.Tests' check (TableEditor's own).</summary>
        private static string[] Shown(TableEditor editor, int column) =>
            editor.Rows.Cast<DataGridViewRow>().Select(r => r.Cells[column].FormattedValue?.ToString()).ToArray();
    }
}
