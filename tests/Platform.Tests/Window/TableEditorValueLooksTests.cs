using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.designsystem;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// #1377 Q1 A (-7954919905): each kind of value in its own look. A typed value is upright in the grid's text colour; a
    /// derived one italic in muted-foreground, on the right in a numeric derived column; an inherited one italic in
    /// tertiary-foreground, with «↓» where it is drawn or measured, and nowhere else. And record row 10: the current cell's
    /// selection shows only with the focus.
    /// </summary>
    // Table rows that were copied are remembered once for the whole process, so the classes that copy take turns (#2515).
    [Collection("Copies table rows")]
    public class TableEditorValueLooksTests
    {
        private const string Id = "piles";
        private const string Mark = " \u2193";
        private const DataGridViewDataErrorContexts Drawn = DataGridViewDataErrorContexts.Formatting | DataGridViewDataErrorContexts.Display;
        private const DataGridViewDataErrorContexts Measured = DataGridViewDataErrorContexts.Formatting | DataGridViewDataErrorContexts.PreferredSize;
        private const DataGridViewDataErrorContexts Copied = DataGridViewDataErrorContexts.Formatting | DataGridViewDataErrorContexts.ClipboardContent;
        private const DataGridViewDataErrorContexts EditStart = DataGridViewDataErrorContexts.Formatting;

        private static readonly TableSchema Piles = new TableSchema(Id, "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Shape", ColumnType.Choice, false, choices: new[] { "Round", "Square" }),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        private static CellValue T(string s) => CellValue.FromText(s);

        private static CellValue N(double d) => CellValue.FromNumber(d);

        // Row 0 is typed; row 1's Shape and Length are blank, and show the fallbacks With sets.
        private static TableSnapshot PilesRead()
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, Piles.Columns.Select(c => c.Header).ToArray(), new[]
            {
                new[] { T("A-01"), T("Square"), N(12) },
                new[] { T("A-02"), CellValue.Empty, CellValue.Empty },
            });
            return store.Read(Piles).Snapshot;
        }

        /// <summary>
        /// An editor with two derived columns after Length, Double (numbers) and Span (text, set numeric), a fallback of
        /// <paramref name="kind"/> on Length and an inherited one on Shape, bound to <see cref="PilesRead"/>. A cell's data
        /// error fails the test (#898).
        /// </summary>
        private static void With(Action<Editor> act, FallbackKind kind = FallbackKind.Inherited, bool contrast = false, bool show = false)
        {
            TableEditorColours colours = contrast ? TableEditorColours.Contrast() : TableEditorColours.From(PackRegistry.ClayLight);
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 400) })
            using (var editor = new Editor(colours) { Dock = DockStyle.Fill })
            {
                form.Controls.Add(editor);
                IntPtr unused = form.Handle;
                editor.AddDerived(new DerivedColumn("Double", "Length",
                    rows => rows.Select(r => r["Length"].IsBlank ? CellValue.Empty : N(r["Length"].Number * 2)).ToList()));
                editor.AddDerived(new DerivedColumn("Span", "Length",
                    rows => rows.Select(r => r["Length"].IsBlank ? CellValue.Empty : T("0-" + r["Length"].Number)).ToList(),
                    numeric: true));
                editor.SetFallback(new BlankFallback("Length", r => N(9), "From Preferences", kind));
                editor.SetFallback(new BlankFallback("Shape", r => T("Round"), "From Settings"));
                editor.Bind(PilesRead());
                if (show) form.Show();
                act(editor);
                Assert.Empty(editor.DataErrors);
            }
        }

        private sealed class Editor : TableEditor
        {
            public Editor(TableEditorColours colours) : base(Piles, colours)
            {
                Look = colours;
                DataError += (s, e) =>
                {
                    DataErrors.Add(e.Exception);
                    e.ThrowException = false;
                };
            }

            public TableEditorColours Look { get; }

            /// <summary>The data errors the grid raised; any one fails the test.</summary>
            public List<Exception> DataErrors { get; } = new List<Exception>();

            /// <summary>The style a cell is drawn in once the editor has formatted it.</summary>
            public DataGridViewCellStyle Style(int row, string column)
            {
                DataGridViewCell cell = Rows[row].Cells[column];
                return FormatCell(cell.ColumnIndex, row, cell.Value, new DataGridViewCellStyle(cell.InheritedStyle)).CellStyle;
            }

            /// <summary>What a cell gives when Windows asks for it in <paramref name="context"/>, as its painting, sizing and copying do.</summary>
            public string Gives(int row, string column, DataGridViewDataErrorContexts context) =>
                (string)Rows[row].Cells[column].GetEditedFormattedValue(row, context);

            public bool Italic(int row, string column) => (Style(row, column).Font ?? Font).Italic;
        }

        private static string TextOf(object data) =>
            data as string ?? (data is MemoryStream stream ? Encoding.UTF8.GetString(stream.ToArray()) : string.Empty);

        [Fact]
        public void A_typed_value_is_upright_in_the_grid_s_text_colour_with_no_mark()
        {
            With(editor =>
            {
                Assert.False(editor.Italic(0, "Length"));
                Assert.Equal(editor.DefaultCellStyle.ForeColor, editor.Style(0, "Length").ForeColor);
                Assert.Equal("12", editor.Gives(0, "Length", Drawn));
                Assert.Equal(ValueKind.Typed, editor.ValueKindAt(editor.Columns["Length"].Index, 0));
            });
        }

        [Fact]
        public void A_derived_value_is_italic_in_muted_foreground_and_a_numeric_column_s_sits_on_the_right()
        {
            With(editor =>
            {
                Assert.True(editor.Italic(0, "Double"));
                Assert.Equal(editor.Look.DerivedText, editor.Style(0, "Double").ForeColor);
                Assert.Equal(ValueKind.Derived, editor.ValueKindAt(editor.Columns["Double"].Index, 0));
                // Span's values are text, which sits on the left unless its column says it is numeric.
                Assert.Equal("0-12", editor.Gives(0, "Span", Drawn));
                Assert.Equal(DataGridViewContentAlignment.MiddleRight, editor.Style(0, "Span").Alignment);
                Assert.Equal(DataGridViewContentAlignment.MiddleLeft, editor.Style(0, "Pile").Alignment);
            });
        }

        [Fact]
        public void An_inherited_value_is_italic_in_tertiary_foreground_with_its_mark_where_it_is_drawn_or_measured()
        {
            With(editor =>
            {
                Assert.True(editor.Italic(1, "Length"));
                Assert.Equal(editor.Look.InheritedText, editor.Style(1, "Length").ForeColor);
                Assert.Equal("9" + Mark, editor.Gives(1, "Length", Drawn));
                Assert.Equal("9" + Mark, editor.Gives(1, "Length", Measured));
                Assert.Equal(ValueKind.Inherited, editor.ValueKindAt(editor.Columns["Length"].Index, 1));
                Assert.Equal("From Preferences", editor.Rows[1].Cells["Length"].ToolTipText);
            });
        }

        [Fact]
        public void Copying_an_edit_s_start_and_UI_Automation_take_an_inherited_value_without_its_mark()
        {
            With(editor =>
            {
                Assert.Equal("9", editor.Gives(1, "Length", Copied));
                Assert.Equal("9", editor.Gives(1, "Length", EditStart));
                Assert.Equal("9", TableCellWords.Value(editor.Rows[1].Cells["Length"]));

                // The grid's own copy, in each format it puts on the clipboard.
                editor.ClearSelection();
                editor.Rows[1].Cells["Length"].Selected = true;
                DataObject copied = editor.GetClipboardContent();
                Assert.NotNull(copied);
                Assert.Contains("9", copied.GetText());
                Assert.DoesNotContain("\u2193", copied.GetText());
                Assert.DoesNotContain("\u2193", TextOf(copied.GetData(DataFormats.CommaSeparatedValue)));
                Assert.DoesNotContain("\u2193", TextOf(copied.GetData(DataFormats.Html)));
            });
        }

        [Fact]
        public void A_choice_s_inherited_value_has_its_mark_where_drawn_and_none_where_its_edit_starts_or_it_is_copied()
        {
            With(editor =>
            {
                Assert.Equal("Round" + Mark, editor.Gives(1, "Shape", Drawn));
                Assert.Equal("Round", editor.Gives(1, "Shape", EditStart));
                Assert.Equal("Round", editor.Gives(1, "Shape", Copied));
                Assert.Equal("Round", TableCellWords.Value(editor.Rows[1].Cells["Shape"]));
                Assert.Equal("Square", editor.Gives(0, "Shape", Drawn));
            });
        }

        [Fact]
        public void A_derived_fallback_looks_as_a_derived_value_does_with_no_mark_and_keeps_its_words()
        {
            With(editor =>
            {
                Assert.True(editor.Italic(1, "Length"));
                Assert.Equal(editor.Look.DerivedText, editor.Style(1, "Length").ForeColor);
                Assert.Equal("9", editor.Gives(1, "Length", Drawn));
                Assert.Equal(ValueKind.Derived, editor.ValueKindAt(editor.Columns["Length"].Index, 1));
                Assert.Equal("From Preferences", editor.Rows[1].Cells["Length"].ToolTipText);
            }, kind: FallbackKind.Derived);
        }

        [Fact]
        public void A_row_s_problem_colour_wins_on_the_text_and_its_italics_and_mark_still_tell_the_kind()
        {
            With(editor =>
            {
                editor.ShowFindings(new[]
                {
                    new Finding("Z-01", Severity.Error, "Bad pile.", null, null, new[] { TableEntities.Row(Id, "A-02") }, null, null),
                });
                Assert.Equal(editor.Look.Error.Value, editor.Style(1, "Length").ForeColor);
                Assert.True(editor.Italic(1, "Length"));
                Assert.Equal("9" + Mark, editor.Gives(1, "Length", Drawn));
            });
        }

        [Theory]
        [MemberData(nameof(TableEditorColoursTests.Packs), MemberType = typeof(TableEditorColoursTests))]
        public void A_derived_and_an_inherited_value_pass_4_5_to_1_on_the_background(string id)
        {
            Pack pack = PackRegistry.All.Single(p => p.Id == id);
            TableEditorColours colours = TableEditorColours.From(pack);
            double derived = PackColours.ContrastRatio(colours.DerivedText, colours.Background);
            double inherited = PackColours.ContrastRatio(colours.InheritedText, colours.Background);
            Assert.True(derived >= 4.5, id + ": derived " + derived.ToString("0.00"));
            Assert.True(inherited >= 4.5, id + ": inherited " + inherited.ToString("0.00"));
        }

        [Fact]
        public void Under_a_contrast_theme_a_derived_value_keeps_Windows_text_and_an_inherited_one_takes_its_grey()
        {
            TableEditorColours colours = TableEditorColours.Contrast();
            Assert.Equal(SystemColors.WindowText, colours.DerivedText);
            Assert.Equal(SystemColors.GrayText, colours.InheritedText);
            With(editor =>
            {
                Assert.Equal(SystemColors.GrayText, editor.Style(1, "Length").ForeColor);
                Assert.Equal("9" + Mark, editor.Gives(1, "Length", Drawn));
            }, contrast: true);
        }

        [Fact]
        public void The_current_cell_s_selection_is_not_drawn_without_the_focus_and_another_cell_s_is()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                editor.Rows[1].Cells["Pile"].Selected = true;
                Assert.False(editor.SelectionShown);
                DataGridViewCellStyle current = editor.Style(0, "Pile");
                Assert.Equal(current.BackColor, current.SelectionBackColor);
                Assert.Equal(current.ForeColor, current.SelectionForeColor);
                DataGridViewCellStyle other = editor.Style(1, "Pile");
                Assert.NotEqual(other.BackColor, other.SelectionBackColor);
            });
        }

        [Fact]
        public void The_current_cell_s_selection_is_drawn_in_a_row_selected_whole_without_the_focus()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                editor.Rows[0].Selected = true;
                Assert.False(editor.SelectionShown);
                DataGridViewCellStyle whole = editor.Style(0, "Pile");
                Assert.NotEqual(whole.BackColor, whole.SelectionBackColor);
            });
        }

        // The ring's colour while the selection is shown, before and after the picture: other tests run beside this one and bring
        // their windows to the front, which takes the focus or closes the menu, so it is shown again.
        private static int RingShown(Editor editor, System.Action show)
        {
            for (int i = 0; i < 40; i++)
            {
                if (!editor.SelectionShown) show();
                bool before = editor.SelectionShown;
                int ring = RingAt(editor);
                if (before && editor.SelectionShown) return ring;
                System.Threading.Thread.Sleep(50);
            }
            throw new Xunit.Sdk.XunitException("The selection did not stay shown while it was drawn, in 40 tries.");
        }

        private static void TakeFocus(Editor editor)
        {
            editor.FindForm().Activate();
            editor.Focus();
            Application.DoEvents();
        }

        // The colour at the right side of the first row's Pile, where its ring runs.
        private static int RingAt(Editor editor)
        {
            Rectangle at = editor.GetCellDisplayRectangle(editor.Columns["Pile"].Index, 0, false);
            using (var picture = new Bitmap(editor.Width, editor.Height))
            {
                editor.DrawToBitmap(picture, new Rectangle(Point.Empty, editor.Size));
                return picture.GetPixel(at.Right - 1, at.Top + at.Height / 2).ToArgb();
            }
        }

        [Fact]
        public void The_current_cell_takes_no_fill_with_the_focus_either_and_its_ring_shows_it()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                Assert.Equal(editor.Colours.SelectionRing.ToArgb(), RingShown(editor, () => TakeFocus(editor)));
                DataGridViewCellStyle focused = editor.Style(0, "Pile");
                Assert.Equal(focused.BackColor, focused.SelectionBackColor);
                Assert.Equal(focused.ForeColor, focused.SelectionForeColor);
            }, show: true);
        }

        [Theory]
        [MemberData(nameof(TableEditorColoursTests.Packs), MemberType = typeof(TableEditorColoursTests))]
        public void A_derived_value_takes_muted_foreground_and_an_inherited_one_tertiary_foreground(string id)
        {
            // Q1 A's two greys, from the pack's own tokens (-7954919905): swapped, they would break the owner's choice.
            Pack pack = PackRegistry.All.Single(p => p.Id == id);
            var t = new WinFormsColors(pack.Colors);
            TableEditorColours colours = TableEditorColours.From(pack);
            Assert.Equal(PackColours.Over(t.Card, t.MutedForeground), colours.DerivedText);
            Assert.Equal(PackColours.Over(t.Card, t.TertiaryForeground), colours.InheritedText);
            Assert.NotEqual(colours.DerivedText, colours.InheritedText);
        }

        [Fact]
        public void Each_kind_s_look_is_given_in_one_place_its_italics_its_colour_and_its_mark()
        {
            TableEditorColours colours = TableEditorColours.From(PackRegistry.ClayLight);
            ValueLook typed = colours.LookOf(ValueKind.Typed);
            Assert.False(typed.Italic);
            Assert.Equal(Color.Empty, typed.Text);
            Assert.Equal(string.Empty, typed.Mark);
            ValueLook derived = colours.LookOf(ValueKind.Derived);
            Assert.True(derived.Italic);
            Assert.Equal(colours.DerivedText, derived.Text);
            Assert.Equal(string.Empty, derived.Mark);
            ValueLook inherited = colours.LookOf(ValueKind.Inherited);
            Assert.True(inherited.Italic);
            Assert.Equal(colours.InheritedText, inherited.Text);
            Assert.Equal(Mark, inherited.Mark);
        }

        [Fact]
        public void The_current_cell_s_ring_is_drawn_while_its_row_menu_is_open_without_the_focus()
        {
            With(editor =>
            {
                Control elsewhere = Elsewhere(editor);
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                Assert.True(elsewhere.Focused);
                Assert.False(editor.SelectionShown);
                editor.OpenRowMenu(0);
                try
                {
                    Assert.True(editor.RowMenu.Visible);
                    Assert.False(editor.ContainsFocus);
                    Assert.True(editor.SelectionShown);
                    Assert.Equal(editor.Colours.SelectionRing.ToArgb(), RingShown(editor, () => editor.OpenRowMenu(0)));
                }
                finally
                {
                    editor.RowMenu.Close();
                }
                Assert.False(editor.SelectionShown);
                Assert.NotEqual(editor.Colours.SelectionRing.ToArgb(), RingAt(editor));
            }, show: true);
        }

        [Fact]
        public void The_current_cell_is_drawn_again_when_its_row_menu_opens_or_closes_and_when_the_focus_leaves()
        {
            With(editor =>
            {
                Control elsewhere = Elsewhere(editor);
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                Rectangle cell = editor.GetCellDisplayRectangle(editor.CurrentCell.ColumnIndex, 0, false);
                var drawn = new List<Rectangle>();
                editor.Invalidated += (s, e) => drawn.Add(e.InvalidRect);
                bool DrawnAgain()
                {
                    bool again = drawn.Any(r => r.IntersectsWith(cell));
                    drawn.Clear();
                    return again;
                }

                drawn.Clear();
                editor.OpenRowMenu(0);
                Assert.True(DrawnAgain(), "the menu opened");
                editor.RowMenu.Close();
                Assert.True(DrawnAgain(), "the menu closed");
                editor.Focus();
                drawn.Clear();
                elsewhere.Focus();
                Assert.True(DrawnAgain(), "the focus left");
            }, show: true);
        }

        // A box beside the grid that takes the focus, so the grid has none (record row 10).
        private static Control Elsewhere(Editor editor)
        {
            Form form = editor.FindForm();
            var box = new TextBox { Dock = DockStyle.Bottom };
            form.Controls.Add(box);
            form.Activate();
            box.Focus();
            return box;
        }
    }
}
