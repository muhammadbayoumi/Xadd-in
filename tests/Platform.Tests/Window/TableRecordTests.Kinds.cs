using System;
using System.Drawing;
using System.Linq;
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
    /// #1377 Q1 A on a page: a record's values in their kinds' looks, as the table's grid draws them, and the page's legend
    /// line (TableView.MakeLegend), which names each kind of value only while a grid, a record or another part of the page
    /// shows one (#1596).
    /// </summary>
    public partial class TableRecordTests
    {
        private const string Mark = " \u2193";
        // The record wraps its values, so the mark is held to its value by a no-break space (#1504).
        private static readonly string HeldMark = (char)0xA0 + "\u2193";
        private const DataGridViewDataErrorContexts Drawn = DataGridViewDataErrorContexts.Formatting | DataGridViewDataErrorContexts.Display;
        private const DataGridViewDataErrorContexts Measured = DataGridViewDataErrorContexts.Formatting | DataGridViewDataErrorContexts.PreferredSize;
        private const DataGridViewDataErrorContexts Copied = DataGridViewDataErrorContexts.Formatting | DataGridViewDataErrorContexts.ClipboardContent;

        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        private static readonly TableSchema Steel = new TableSchema("steel", "Steel", new string[0], new[]
        {
            new ColumnSpec("Cover", ColumnType.Number, true, unit: "mm"),
            new ColumnSpec("Grade", ColumnType.Text, false),
            new ColumnSpec("Note", ColumnType.Text, false),
        }, new TableSheetLayout("Steel"));

        private static readonly RecordSection[] SteelSections =
        {
            new RecordSection("Steel", null, new[] { RecordRow.Column("Cover", null), RecordRow.Column("Grade", null) }),
        };

        private static CellValue N(double d) => CellValue.FromNumber(d);

        private static CellValue T(string s) => CellValue.FromText(s);

        private static TableSnapshot ReadOf(TableSchema schema, params CellValue[][] rows)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), rows);
            return store.Read(schema).Snapshot;
        }

        // Piles' derived column: twice the length, blank where the length is.
        private static DerivedColumn Double() =>
            new DerivedColumn("Double", "Length", rows => rows.Select(r => r["Length"].IsBlank ? CellValue.Empty : N(r["Length"].Number * 2)).ToList());

        // The legend's words as the page shows them, or null while it is hidden.
        private static string Words(Control legend) =>
            VisibleSet(legend) ? string.Concat(legend.Controls.Cast<Control>().Select(c => c.Text)) : null;

        // A page of two tables, Piles and Steel, in a window never shown. Each Steel row read below has a Note, so a row
        // whose Cover and Grade are blank is still a row.
        private static void WithPage(WindowTheme theme, Action<TableView, TableView> act)
        {
            using (var window = new TestWindow())
            using (var view = new WindowView(window, theme, new DrawnFrameTests.FakeApi(), new FakeControlThemeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                TableView piles = view.CreateTable(Piles);
                TableView steel = view.CreateTable(Steel);
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 600) })
                {
                    steel.Dock = DockStyle.Top;
                    piles.Dock = DockStyle.Top;
                    form.Controls.Add(steel);
                    form.Controls.Add(piles);
                    IntPtr made = form.Handle;
                    act(piles, steel);
                }
            }
        }

        [Fact]
        public void A_record_s_inherited_value_is_italic_in_its_kind_s_colour_with_its_mark_only_where_drawn_or_measured()
        {
            WithPage(Light, (piles, steel) =>
            {
                steel.SetFallback(new BlankFallback("Grade", r => T("B420"), "From Settings"));
                steel.ShowAsRecord(SteelSections);
                steel.Bind(ReadOf(Steel, new[] { N(50), CellValue.Empty, T("x") }));
                DataGridViewCell grade = steel.Record.Grids[0].Rows[1].Cells[TableRecord.ValueName];
                Assert.Equal("B420", grade.Value);
                Assert.True(grade.Style.Font.Italic);
                Assert.Equal(TableEditorColours.For(Light).InheritedText, grade.Style.ForeColor);
                Assert.Equal("B420" + HeldMark, grade.GetEditedFormattedValue(1, Drawn));
                Assert.Equal("B420" + HeldMark, grade.GetEditedFormattedValue(1, Measured));
                // Copied, its edit started, or read out, the value is its words alone.
                Assert.Equal("B420", grade.GetEditedFormattedValue(1, Copied));
                Assert.Equal("B420", grade.FormattedValue);
                Assert.Equal("B420", grade.AccessibilityObject.Value);

                // A typed value keeps the grid's colour and has no mark.
                DataGridViewCell cover = steel.Record.Grids[0].Rows[0].Cells[TableRecord.ValueName];
                Assert.Equal("50", cover.GetEditedFormattedValue(0, Drawn));
                Assert.True(cover.Style.ForeColor.IsEmpty);
            });
        }

        [Fact]
        public void A_record_s_derived_fallback_takes_the_derived_look_and_a_problem_s_colour_wins_over_a_kind_s()
        {
            WithPage(Light, (piles, steel) =>
            {
                steel.SetFallback(new BlankFallback("Grade", r => T("B500"), "From the pile type", FallbackKind.Derived));
                steel.SetFallback(new BlankFallback("Cover", r => N(75), "From Settings"));
                steel.ShowAsRecord(SteelSections);
                steel.Bind(ReadOf(Steel, new[] { CellValue.Empty, CellValue.Empty, T("x") }));
                TableEditorColours light = TableEditorColours.For(Light);
                DataGridViewCell cover = steel.Record.Grids[0].Rows[0].Cells[TableRecord.ValueName];
                DataGridViewCell grade = steel.Record.Grids[0].Rows[1].Cells[TableRecord.ValueName];
                Assert.True(grade.Style.Font.Italic);
                Assert.Equal(light.DerivedText, grade.Style.ForeColor);
                Assert.Equal("B500", grade.GetEditedFormattedValue(1, Drawn));
                // Cover is required, so its blank is the read's error: the error's colour wins on the text, and the italics
                // and the mark still tell the kind (as TableEditor.FormatAnswers' role colour does in the grid).
                Assert.Equal(light.Error.Value, cover.Style.ForeColor);
                Assert.True(cover.Style.Font.Italic);
                Assert.Equal("75" + HeldMark, cover.GetEditedFormattedValue(0, Drawn));

                // A new theme recolours the kind.
                steel.ApplyTheme(Dark);
                Assert.Equal(TableEditorColours.For(Dark).DerivedText, grade.Style.ForeColor);
            });
        }

        [Fact]
        public void The_legend_is_hidden_while_the_page_shows_only_typed_values_or_blanks()
        {
            WithPage(Light, (piles, steel) =>
            {
                piles.AddDerived(Double());
                piles.Bind(ReadOf(Piles, new[] { T("A-01"), CellValue.Empty }));
                steel.ShowAsRecord(SteelSections);
                steel.Bind(ReadOf(Steel, new[] { N(50), T("B500"), T("x") }));
                Control legend = piles.MakeLegend(new[] { piles, steel });
                Assert.Same(legend, piles.Legend);
                // The derived column shows only a blank: no kind to name.
                Assert.Null(Words(legend));

                // A read is told to the legend.
                piles.Bind(ReadOf(Piles, new[] { T("A-01"), N(12) }));
                Assert.Equal("Typed \u00B7 Derived", Words(legend));
            });
        }

        [Fact]
        public void A_derived_value_a_recompute_brings_is_named_in_the_legend()
        {
            // #1607's gate, architecture SHOULD-1: a value that follows something outside its table (RecomputeDerived) is
            // told to the legend as a read is.
            WithPage(Light, (piles, steel) =>
            {
                CellValue outside = CellValue.Empty;
                piles.AddDerived(new DerivedColumn("Outside", "Length", rows => rows.Select(r => outside).ToList()));
                piles.Bind(ReadOf(Piles, new[] { T("A-01"), N(12) }));
                steel.ShowAsRecord(SteelSections);
                steel.Bind(ReadOf(Steel, new[] { N(50), T("B500"), T("x") }));
                Control legend = piles.MakeLegend(new[] { piles, steel });
                Assert.Null(Words(legend));

                outside = T("x");
                piles.RecomputeDerived();
                Assert.Equal("Typed \u00B7 Derived", Words(legend));
            });
        }

        [Fact]
        public void A_column_the_page_fills_is_named_derived_in_the_legend()
        {
            WithPage(Light, (piles, steel) =>
            {
                piles.SetFilled("Length");
                piles.Bind(ReadOf(Piles, new[] { T("A-01"), CellValue.Empty }));
                steel.ShowAsRecord(SteelSections);
                steel.Bind(ReadOf(Steel, new[] { N(50), T("B500"), T("x") }));
                Control legend = piles.MakeLegend(new[] { piles, steel });
                // The filled column shows only a blank: no kind to name.
                Assert.Null(Words(legend));

                piles.Bind(ReadOf(Piles, new[] { T("A-01"), N(12) }));
                Assert.Equal("Typed \u00B7 Derived", Words(legend));
            });
        }

        [Fact]
        public void The_legend_names_both_kinds_in_order_and_a_record_s_by_what_the_record_shows()
        {
            WithPage(Light, (piles, steel) =>
            {
                piles.AddDerived(Double());
                piles.Bind(ReadOf(Piles, new[] { T("A-01"), N(12) }));
                steel.SetFallback(new BlankFallback("Grade", r => T("B420"), "From Settings"));
                steel.ShowAsRecord(SteelSections);
                // The record shows the first row, typed; the hidden grid's second row would show the fallback.
                steel.Bind(ReadOf(Steel, new[] { N(50), T("B500"), T("x") }, new[] { N(60), CellValue.Empty, T("x") }));
                Control legend = piles.MakeLegend(new[] { piles, steel });
                Assert.Equal("Typed \u00B7 Derived", Words(legend));

                // Steel's read is told to the legend that Piles keeps.
                steel.Bind(ReadOf(Steel, new[] { N(50), CellValue.Empty, T("x") }));
                Assert.Equal("Typed \u00B7 Inherited" + Mark + " \u00B7 Derived", Words(legend));
            });
        }

        [Fact]
        public void The_legend_follows_a_table_shown_as_its_record_after_the_line_was_made()
        {
            WithPage(Light, (piles, steel) =>
            {
                piles.Bind(ReadOf(Piles, new[] { T("A-01"), N(12) }));
                steel.SetFallback(new BlankFallback("Grade", r => T("B420"), "From Settings"));
                // The grid's second row shows the fallback.
                steel.Bind(ReadOf(Steel, new[] { N(50), T("B500"), T("x") }, new[] { N(60), CellValue.Empty, T("x") }));
                Control legend = piles.MakeLegend(new[] { piles, steel });
                Assert.Equal("Typed \u00B7 Inherited" + Mark, Words(legend));

                // Shown as its record, Steel shows its first row, typed: with no read since, the line names what the record
                // shows (#1596: a table says its kinds may have changed when it is shown as its record).
                steel.ShowAsRecord(SteelSections);
                Assert.Null(Words(legend));
            });
        }

        [Fact]
        public void The_legend_follows_a_fallback_and_an_added_row_and_the_new_row_line_shows_no_kind()
        {
            WithPage(Light, (piles, steel) =>
            {
                piles.Bind(ReadOf(Piles, new[] { T("A-01"), N(12) }));
                piles.ShowNewRowLine = true;
                Control legend = piles.MakeLegend(new[] { piles, steel });
                // The «*» row is blank and shows no fallback (#1285 rule 6), and every other row's Length is typed.
                piles.SetFallback(new BlankFallback("Length", r => N(9), "From Preferences"));
                Assert.Null(Words(legend));

                // A row added by the window shows the fallback.
                piles.AddRow();
                Assert.Equal("Typed \u00B7 Inherited" + Mark, Words(legend));

                // A fallback set again with no value leaves nothing to name.
                piles.SetFallback(new BlankFallback("Length", r => CellValue.Empty, "From Preferences"));
                Assert.Null(Words(legend));
            });
        }

        [Fact]
        public void The_legend_s_words_take_their_kinds_looks_a_new_theme_and_a_new_DPI_and_go_with_their_view()
        {
            WithPage(Light, (piles, steel) =>
            {
                piles.AddDerived(Double());
                piles.SetFallback(new BlankFallback("Length", r => N(9), "From Preferences"));
                piles.Bind(ReadOf(Piles, new[] { T("A-01"), N(12) }, new[] { T("A-02"), CellValue.Empty }));
                Control legend = piles.MakeLegend(new[] { piles, steel });
                Label[] words = legend.Controls.Cast<Label>().ToArray();
                Assert.Equal(new[] { "Typed", " \u00B7 ", "Inherited" + Mark, " \u00B7 ", "Derived" }, words.Select(w => w.Text));
                TableEditorColours light = TableEditorColours.For(Light);
                Assert.False(words[0].Font.Italic);
                Assert.Equal(light.Foreground, words[0].ForeColor);
                Assert.True(words[2].Font.Italic);
                Assert.Equal(light.InheritedText, words[2].ForeColor);
                Assert.True(words[4].Font.Italic);
                Assert.Equal(light.DerivedText, words[4].ForeColor);

                piles.ApplyTheme(Dark);
                words = legend.Controls.Cast<Label>().ToArray();
                TableEditorColours dark = TableEditorColours.For(Dark);
                Assert.Equal(dark.Foreground, words[0].ForeColor);
                Assert.Equal(dark.InheritedText, words[2].ForeColor);
                Assert.Equal(dark.DerivedText, words[4].ForeColor);
                Assert.Equal(Dark.Background, legend.BackColor);

                int height = words[0].Font.Height;
                Font italic = words[2].Font;
                piles.ApplyDpi(144);
                Label[] after = legend.Controls.Cast<Label>().ToArray();
                // The words are made again in the new fonts, and the old italic goes with the old words.
                Assert.All(words, w => Assert.True(w.IsDisposed));
                Assert.True(after[0].Font.Height > height);
                Assert.True(after[2].Font.Italic);
                Assert.Throws<ArgumentException>(() => italic.GetHeight());
                // The page gives the room above it (PageArea.BodyInset); under it stand the 14 px between two blocks.
                Assert.Equal(new Padding(0, 0, 0, 21), legend.Padding);

                piles.Dispose();
                Assert.True(legend.IsDisposed);
            });
        }

        [Fact]
        public void The_legend_names_a_kind_another_part_of_the_page_shows_in_the_kinds_order()
        {
            WithPage(Light, (piles, steel) =>
            {
                piles.AddDerived(Double());
                piles.Bind(ReadOf(Piles, new[] { T("A-01"), N(12) }));
                steel.ShowAsRecord(SteelSections);
                steel.Bind(ReadOf(Steel, new[] { N(50), T("B500"), T("x") }));
                using (var line = new TypeLine())
                {
                    line.Show(inherited: true, derived: false);
                    // The grids show typed and derived values, and the line an inherited one: the legend names all three, in
                    // their order.
                    Control legend = piles.MakeLegend(new[] { piles, steel }, line);
                    Assert.Equal("Typed \u00B7 Inherited" + Mark + " \u00B7 Derived", Words(legend));
                }
            });
        }

        [Fact]
        public void The_legend_follows_another_part_s_kinds_and_stops_watching_it_when_made_again_or_gone()
        {
            WithPage(Light, (piles, steel) =>
            {
                piles.Bind(ReadOf(Piles, new[] { T("A-01"), N(12) }));
                using (var line = new TypeLine())
                {
                    // A null view or part is left out.
                    Control legend = piles.MakeLegend(new[] { piles, steel, null }, line, null);
                    Assert.Null(Words(legend));
                    Assert.Equal(1, line.Watchers);

                    line.Show(inherited: true, derived: false);
                    Assert.Equal("Typed \u00B7 Inherited" + Mark, Words(legend));
                    line.Show(inherited: false, derived: true);
                    Assert.Equal("Typed \u00B7 Derived", Words(legend));
                    line.Show(inherited: false, derived: false);
                    Assert.Null(Words(legend));

                    // A line made again names and watches only the parts it is given: here, the tables alone.
                    line.Show(inherited: true, derived: false);
                    Control again = piles.MakeLegend(new[] { piles, steel }, null);
                    Assert.Equal(0, line.Watchers);
                    Assert.Null(Words(again));

                    // The view that keeps the line goes, and the line's parts stop telling it.
                    piles.MakeLegend(new[] { piles, steel }, line);
                    Assert.Equal(1, line.Watchers);
                    piles.Dispose();
                    Assert.Equal(0, line.Watchers);
                    line.Show(inherited: false, derived: true);
                }
            });
        }

        [Fact]
        public void The_legend_no_longer_names_what_a_part_gone_with_its_page_showed()
        {
            WithPage(Light, (piles, steel) =>
            {
                piles.Bind(ReadOf(Piles, new[] { T("A-01"), N(12) }));
                steel.SetFallback(new BlankFallback("Grade", r => T("B420"), "From Settings"));
                steel.ShowAsRecord(SteelSections);
                steel.Bind(ReadOf(Steel, new[] { N(50), CellValue.Empty, T("x") }));
                using (var line = new TypeLine())
                {
                    line.Show(inherited: false, derived: true);
                    Control legend = piles.MakeLegend(new[] { piles, steel }, line);
                    Assert.Equal("Typed \u00B7 Inherited" + Mark + " \u00B7 Derived", Words(legend));

                    // Steel goes, as with a page made again: at the next change the line names what the others show.
                    steel.Dispose();
                    piles.Bind(ReadOf(Piles, new[] { T("A-02"), N(14) }));
                    Assert.Equal("Typed \u00B7 Derived", Words(legend));

                    // The type line goes too, and still holds what it showed, as a control keeps its state when it goes: the
                    // line no longer names it.
                    line.Dispose();
                    piles.Bind(ReadOf(Piles, new[] { T("A-03"), N(16) }));
                    Assert.Null(Words(legend));
                }
            });
        }

        // A part of a page outside its grids, as Cage's type line is (#1596): a control, as that line is, which keeps what it
        // shows when it goes. It shows the kinds it is told to, says so, and counts the legend lines that watch it.
        private sealed class TypeLine : Control, IShowsValueKinds
        {
            private bool _inherited;
            private bool _derived;
            private EventHandler _changed;

            public event EventHandler KindsChanged
            {
                add { _changed += value; }
                remove { _changed -= value; }
            }

            public int Watchers => _changed?.GetInvocationList().Length ?? 0;

            public void KindsShown(out bool inherited, out bool derived)
            {
                inherited = _inherited;
                derived = _derived;
            }

            public void Show(bool inherited, bool derived)
            {
                _inherited = inherited;
                _derived = derived;
                _changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
