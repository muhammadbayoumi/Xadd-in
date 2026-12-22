using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using mbi.platform.hosting;
using mbi.platform.window;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// Each value on the line under a <see cref="ChoiceRow"/> takes its kind's look, as the tables draw a value of that kind
    /// (#1377 Q1 A, -7954919905; #1299 stage 5 round 5, reviewer 1's should fix 1):
    /// - a typed value is upright, in the line's colour;
    /// - a derived one is italic, in muted-foreground;
    /// - an inherited one is italic, in tertiary-foreground, with «↓» after it.
    /// Each look comes from <see cref="TableEditorColours.LookOf"/>, so the line decides none of its own. The mark is measured
    /// with its value, and a screen reader hears the value without it, as it hears a cell's. The row tells the page's legend
    /// line which kinds its line shows (<see cref="IShowsValueKinds"/>, #1596), so the legend names the line's kinds too.
    /// </summary>
    public class ChoiceRowLookTests
    {
        private const string Mark = " \u2193";
        private static readonly string Dot = " " + (char)0xB7 + " ";

        public static TheoryData<string> Themes => new TheoryData<string> { "clay.light", "clay.dark", "supabase.light", "supabase.dark", "contrast" };

        [Theory]
        [MemberData(nameof(Themes))]
        public void Each_value_on_the_line_takes_its_kind_s_look_from_the_tables_one_place(string theme)
        {
            Sta.Run(() =>
            {
                WindowTheme window = ThemeOf(theme);
                TableEditorColours values = TableEditorColours.For(window);
                using (ChoiceRow row = RowWith(window, Line(FallbackKind.Inherited)))
                {
                    IReadOnlyList<ChoiceRowPiece> pieces = row.LinePieces;
                    Color words = window.Choice.Words;
                    // The type, the words before each value, and a typed value: upright, in the line's colour.
                    Piece(pieces, "P2", false, words);
                    Piece(pieces, "\u00d8", false, words);
                    Piece(pieces, "900 mm", false, words);
                    Piece(pieces, "cover ", false, words);
                    Piece(pieces, "cage length ", false, words);
                    Piece(pieces, "14000 mm", false, words);
                    Piece(pieces, "mass per pile ", false, words);
                    // Settings' cover, taken as it is: inherited, with its mark.
                    Piece(pieces, "75 mm" + Mark, true, values.LookOf(ValueKind.Inherited).Text);
                    // The count and the mass, worked out: derived.
                    Piece(pieces, "2 piles", true, values.LookOf(ValueKind.Derived).Text);
                    Piece(pieces, "512.3 kg", true, values.LookOf(ValueKind.Derived).Text);
                    Assert.All(pieces.Where(p => p.Text == Dot), p =>
                    {
                        Assert.False(p.Italic);
                        Assert.Equal(words.ToArgb(), p.Colour.ToArgb());
                    });
                    // Only the inherited value carries the mark.
                    Assert.Single(pieces, p => p.Text.EndsWith(Mark, StringComparison.Ordinal));
                }
            });
        }

        [Fact]
        public void An_inherited_value_s_mark_is_measured_with_it_and_the_next_part_starts_after_it()
        {
            Sta.Run(() =>
            {
                WindowTheme window = WindowTheme.From(PackRegistry.ClayLight);
                using (ChoiceRow row = RowWith(window, Line(FallbackKind.Derived)))
                {
                    ChoiceRowPiece derived = row.LinePieces.Single(p => p.Text == "75 mm");
                    row.SetLine(Line(FallbackKind.Inherited));
                    IReadOnlyList<ChoiceRowPiece> pieces = row.LinePieces;
                    ChoiceRowPiece inherited = pieces.Single(p => p.Text == "75 mm" + Mark);
                    // Both italic, the same value: only the mark makes the inherited one wider.
                    Assert.True(inherited.Box.Width > derived.Box.Width,
                                "inherited " + inherited.Box.Width + " px, derived " + derived.Box.Width + " px");
                    // No piece is drawn over the one before it on its line.
                    for (int i = 1; i < pieces.Count; i++)
                        if (pieces[i].Box.Top == pieces[i - 1].Box.Top)
                            Assert.True(pieces[i].Box.Left >= pieces[i - 1].Box.Right,
                                        "'" + pieces[i].Text + "' starts at " + pieces[i].Box.Left + ", before '" + pieces[i - 1].Text
                                        + "' ends at " + pieces[i - 1].Box.Right);
                }
            });
        }

        [Fact]
        public void A_screen_reader_hears_each_value_without_its_mark()
        {
            Sta.Run(() =>
            {
                using (ChoiceRow row = RowWith(WindowTheme.From(PackRegistry.ClayLight), Line(FallbackKind.Inherited)))
                {
                    Assert.Equal("P2" + Dot + "\u00d8" + "900 mm" + Dot + "cover 75 mm" + Dot + "cage length 14000 mm" + Dot + "2 piles"
                                 + Dot + "mass per pile 512.3 kg", row.AccessibilityObject.Description);
                    Assert.DoesNotContain("\u2193", row.AccessibilityObject.Description);
                }
            });
        }

        [Fact]
        public void A_new_theme_draws_each_kind_in_the_new_theme_s_colours()
        {
            // The line keeps each value's kind, not its colour: a theme changed while the line shows takes each kind's colour
            // from the new theme, as the tables do.
            Sta.Run(() =>
            {
                using (ChoiceRow row = RowWith(WindowTheme.From(PackRegistry.ClayLight), Line(FallbackKind.Inherited)))
                {
                    WindowTheme dark = WindowTheme.From(PackRegistry.ClayDark);
                    row.ApplyTheme(dark);
                    TableEditorColours values = TableEditorColours.For(dark);
                    IReadOnlyList<ChoiceRowPiece> pieces = row.LinePieces;
                    Piece(pieces, "75 mm" + Mark, true, values.LookOf(ValueKind.Inherited).Text);
                    Piece(pieces, "2 piles", true, values.LookOf(ValueKind.Derived).Text);
                    Piece(pieces, "900 mm", false, dark.Choice.Words);
                }
            });
        }

        [Fact]
        public void The_row_tells_the_page_s_legend_which_kinds_its_line_shows_after_each_line()
        {
            // The page's legend line names each kind of value while a part of the page shows one, and asks again each time a
            // part says its kinds may have changed (TableView.MakeLegend, #1596). The row is such a part: it shows a kind while
            // a value on its line is drawn in that kind's look, and says so after each line it is given, as a table does after
            // each read.
            Sta.Run(() =>
            {
                using (ChoiceRow row = RowWith(WindowTheme.From(PackRegistry.ClayLight), Line(FallbackKind.Inherited)))
                {
                    IShowsValueKinds part = row;
                    int told = 0;
                    part.KindsChanged += (sender, e) =>
                    {
                        Assert.Same(row, sender);
                        told++;
                    };
                    Shows(part, inherited: true, derived: true);

                    row.SetLine(Line(FallbackKind.Derived));
                    Assert.Equal(1, told);
                    Shows(part, inherited: false, derived: true);

                    // Typed values, words alone and the dash show neither kind.
                    row.SetLine(new[] { new ChoiceRowRun("P2"), new ChoiceRowRun("cover ", "75 mm"), new ChoiceRowRun("mass per pile ", "\u2013") });
                    Assert.Equal(2, told);
                    Shows(part, inherited: false, derived: false);

                    // A part of a kind with no value draws nothing in that kind's look, so it shows none, as a blank cell.
                    row.SetLine(new[] { new ChoiceRowRun("P2"), new ChoiceRowRun("cover ", string.Empty, FallbackKind.Inherited) });
                    Assert.Equal(3, told);
                    Shows(part, inherited: false, derived: false);

                    // No line shows none.
                    row.SetLine(Line(FallbackKind.Inherited));
                    row.SetLine(null);
                    Assert.Equal(5, told);
                    Shows(part, inherited: false, derived: false);
                }
            });
        }

        private static void Shows(IShowsValueKinds part, bool inherited, bool derived)
        {
            part.KindsShown(out bool i, out bool d);
            Assert.True(inherited == i, inherited ? "shows no inherited value" : "shows an inherited value");
            Assert.True(derived == d, derived ? "shows no derived value" : "shows a derived value");
        }

        // The line Cage's type line is made of for a type whose Cover and Pile count are blank (#1299 part c): its cover, of
        // the kind given, and its count and mass worked out.
        private static IReadOnlyList<ChoiceRowRun> Line(FallbackKind cover) => new[]
        {
            new ChoiceRowRun("P2"),
            new ChoiceRowRun("\u00d8", "900 mm"),
            new ChoiceRowRun("cover ", "75 mm", cover),
            new ChoiceRowRun("cage length ", "14000 mm"),
            new ChoiceRowRun(string.Empty, "2 piles", FallbackKind.Derived),
            new ChoiceRowRun("mass per pile ", "512.3 kg", FallbackKind.Derived),
        };

        // A row wide enough for the whole line on one line of words, at 100 %, P2 chosen.
        private static ChoiceRow RowWith(WindowTheme theme, IReadOnlyList<ChoiceRowRun> line)
        {
            var row = new ChoiceRow("Pile type", theme, DpiScale.Default);
            row.SetChoices(new[] { "P1", "P2", "P3" }.Select(m => new ChoiceRowItem(m)).ToList(), "P2");
            row.Bounds = new Rectangle(0, 0, 1600, 100);
            IntPtr unused = row.Handle;
            row.SetLine(line);
            row.PerformLayout();
            return row;
        }

        private static void Piece(IReadOnlyList<ChoiceRowPiece> pieces, string text, bool italic, Color colour)
        {
            ChoiceRowPiece piece = Assert.Single(pieces, p => p.Text == text);
            Assert.True(italic == piece.Italic, "'" + text + "' is " + (piece.Italic ? "italic" : "upright"));
            Assert.True(colour.ToArgb() == piece.Colour.ToArgb(), "'" + text + "' is drawn in " + piece.Colour + ", not " + colour);
        }

        private static WindowTheme ThemeOf(string id)
        {
            switch (id)
            {
                case "clay.light": return WindowTheme.From(PackRegistry.ClayLight);
                case "clay.dark": return WindowTheme.From(PackRegistry.ClayDark);
                case "supabase.light": return WindowTheme.From(PackRegistry.SupabaseLight);
                case "supabase.dark": return WindowTheme.From(PackRegistry.SupabaseDark);
                case "contrast": return WindowTheme.Contrast();
                default: throw new ArgumentOutOfRangeException(nameof(id), id, null);
            }
        }
    }
}
