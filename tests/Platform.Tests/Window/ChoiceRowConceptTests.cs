using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The row against concept v26, the floor of every RebarX window piece's content (the owner, #1644 -7968946962 and
    /// -7970010243), as #1644's checklist measures it (#1299 stage 5 round 7, -7975079537):
    /// - the label and the line are v26's secondary text, 12.5 (CG-T1, CG-09);
    /// - A's choices have v26's 12 on each side of their words (CG-S4, CG-A5), and B keeps its own 8;
    /// - A's first and last choices centre their words on their fill, inside the group's edge (CG-A5);
    /// - the line starts where the label does, at the content's left, as mock A's line and every block of v26's page do
    ///   (CG-A1), on each line it takes;
    /// - a part wider than the line wraps its words at the line's left, so nothing of it is cut (round 7, reviewer 2's S1).
    /// </summary>
    public class ChoiceRowConceptTests
    {
        private const int Dpi150 = 144;
        private const TextFormatFlags OneLine = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;

        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        [InlineData(192)]
        public void The_label_and_the_line_are_concept_v26s_secondary_text_12_5(int dpi)
        {
            // v26's «Pile type» is its .sub, 12.5 px (#1644 CG-T1), and its card's sub line the same (CG-09); the row drew both
            // at 14.
            Sta.Run(() =>
            {
                using (ChoiceRow row = Row(ChoiceRowLook.A, dpi, 2000, Line()))
                {
                    Assert.Equal(GraphicsUnit.Pixel, row.Font.Unit);
                    Assert.Equal(12.5 * dpi / DpiScale.Default, row.Font.Size, 3);
                }
            });
        }

        [Theory]
        [InlineData(ChoiceRowLook.A, 12)]
        [InlineData(ChoiceRowLook.B, 8)]
        public void A_choice_has_its_looks_room_on_each_side_of_its_words(ChoiceRowLook look, int room)
        {
            // A is v26's group: padding 4 / 12 (#1644 CG-S4, CG-A5). B is Claude's control, with Supabase's px-2 (row 6). The
            // marks are wide enough that no choice is held at its least width.
            Sta.Run(() =>
            {
                using (ChoiceRow row = Row(look, Dpi150, 2000, null, new[] { "P10", "P20", "P300" }))
                    Assert.All(row.Buttons, choice => Assert.Equal(Measure(choice.Text, choice.Font) + 2 * DpiScale.ToPixels(room, Dpi150),
                                                                   choice.Width));
            });
        }

        public static TheoryData<int, int> Ends => new TheoryData<int, int> { { Dpi150, 0 }, { Dpi150, 2 }, { 384, 0 }, { 384, 2 } };

        [Theory]
        [MemberData(nameof(Ends))]
        public void In_A_the_first_and_last_choices_centre_their_words_on_their_fill(int dpi, int chosen)
        {
            // The group's edge lies inside the line's first and last choices. Their words were centred on the whole choice, edge
            // and all, so they sat half the edge off the fill's middle: P1's ink 12 px from its fill's left and 15 from its right
            // at 150 %, where v26's is 20 and 20 (#1644 CG-A5). An H is as far from its box on either side, so its ink tells.
            // At 400 % half the edge is 2 px, past the rounding.
            Sta.Run(() =>
            {
                WindowTheme theme = WindowTheme.From(PackRegistry.ClayLight);
                using (ChoiceRow row = Row(ChoiceRowLook.A, dpi, 4000, null, new[] { "H", "HH", "HHH" }, chosen))
                using (Bitmap picture = Print(row.Buttons[chosen]))
                {
                    Color fill = theme.Choice.ChosenFill;
                    int middle = picture.Height / 2;
                    List<int> filled = Enumerable.Range(0, picture.Width).Where(x => Same(picture.GetPixel(x, middle), fill)).ToList();
                    int left = filled.Min(), right = filled.Max();
                    var ink = new List<int>();
                    for (int y = picture.Height / 4; y <= picture.Height * 3 / 4; y++)
                        for (int x = left; x <= right; x++)
                            if (Far(picture.GetPixel(x, y), fill)) ink.Add(x);
                    Assert.NotEmpty(ink);
                    int before = ink.Min() - left, after = right - ink.Max();
                    Assert.True(Math.Abs(before - after) <= 1,
                        row.Buttons[chosen].Text + " at " + dpi + " DPI: its words are " + before + " px from its fill's left and " + after + " from its right");
                }
            });
        }

        [Fact]
        public void The_line_starts_at_the_labels_left_on_every_line_it_takes()
        {
            // As mock A's line and every block of v26's page start at the content's left (#1644 CG-A1, CG-09); it started under
            // the choices. The row is narrow, so the line takes more than one line.
            Sta.Run(() =>
            {
                using (ChoiceRow row = Row(ChoiceRowLook.A, DpiScale.Default, 240, Line()))
                {
                    IReadOnlyList<ChoiceRowPiece> pieces = row.LinePieces;
                    List<ChoiceRowPiece> starts = pieces.Where((p, i) => i == 0 || p.Box.Top > pieces[i - 1].Box.Top).ToList();
                    Assert.True(starts.Count >= 2, "the line takes " + starts.Count + " line");
                    Assert.All(starts, p => Assert.True(p.Box.Left == row.LabelBounds.Left,
                        "'" + p.Text + "' starts a line at " + p.Box.Left + ", the label at " + row.LabelBounds.Left));
                }
            });
        }

        [Theory]
        [InlineData(96)]
        [InlineData(192)]
        public void A_part_wider_than_the_line_wraps_its_words_at_the_lines_left_and_shows_whole(int dpi)
        {
            // At the window's least page, WindowSizes.PageFloor wide (WCAG 2.2's reflow width), Cage's row is the page's width,
            // and the reason its line ends with while Excel edits a cell of RebarX_Parties is wider than the line: 358 px at
            // 96 DPI. It was cut with an ellipsis, and the part cut was the one that says why (#1299 stage 5 round 7,
            // reviewer 2's S1). Its words wrap at the line's left, as the note's do, and each piece shows whole.
            const string why = "Not drawn: the table RebarX_Parties could not be read (Busy)";
            Sta.Run(() =>
            {
                int width = DpiScale.ToPixels(WindowSizes.PageFloor, dpi);
                using (ChoiceRow row = Row(ChoiceRowLook.A, dpi, width, new[] { new ChoiceRowRun("P1"), new ChoiceRowRun(why) }))
                using (var italic = new Font(row.Font, FontStyle.Italic))
                {
                    IReadOnlyList<ChoiceRowPiece> pieces = row.LinePieces;
                    // Every piece is words, no value: each keeps the line's look, upright and in its colour, wrapped or not.
                    Color words = WindowTheme.From(PackRegistry.ClayLight).Choice.Words;
                    Assert.All(pieces, p =>
                    {
                        int needs = Measure(p.Text, p.Italic ? italic : row.Font);
                        Assert.True(p.Box.Width >= needs, "'" + p.Text + "' has " + p.Box.Width + " px of the " + needs + " it needs");
                        Assert.True(p.Box.Left >= 0 && p.Box.Right <= width, "'" + p.Text + "' lies at " + p.Box + " in a row " + width + " wide");
                        Assert.False(p.Italic, "'" + p.Text + "' is italic");
                        Assert.True(Same(words, p.Colour), "'" + p.Text + "' is drawn in " + p.Colour + ", not the line's " + words);
                    });
                    Assert.EndsWith(why, string.Concat(pieces.Select(p => p.Text)));
                    Assert.True(pieces.Select(p => p.Box.Top).Distinct().Count() >= 3, "the reason takes one line");
                }
            });
        }

        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        public void At_the_least_page_no_piece_of_the_line_is_cut_whatever_the_length_of_a_parts_words(int dpi)
        {
            // A part's value follows its words, and where it does not fit after the last of them it starts the next line
            // whole: a value is never split or cut. Every length of words from one word to four lines of them is laid out,
            // so that some leave the last of their lines too full for the value after it.
            Sta.Run(() =>
            {
                int width = DpiScale.ToPixels(WindowSizes.PageFloor, dpi);
                for (int n = 1; n <= 40; n++)
                {
                    string words = string.Concat(Enumerable.Repeat("words ", n));
                    var line = new[] { new ChoiceRowRun("P1"), new ChoiceRowRun(words, "512.3 kg", FallbackKind.Derived, "(the mass's words)") };
                    using (ChoiceRow row = Row(ChoiceRowLook.A, dpi, width, line))
                    using (var italic = new Font(row.Font, FontStyle.Italic))
                    {
                        foreach (ChoiceRowPiece p in row.LinePieces)
                        {
                            int needs = Measure(p.Text, p.Italic ? italic : row.Font);
                            Assert.True(p.Box.Left >= 0 && p.Box.Width >= needs && p.Box.Right <= width,
                                n + " words: '" + p.Text + "' lies at " + p.Box + ", " + needs + " px wide, in a row " + width + " wide");
                        }
                        Assert.EndsWith(words + "512.3 kg", string.Concat(row.LinePieces.Select(p => p.Text)));
                    }
                }
            });
        }

        // P2's line, as Cage draws one: a typed value, an inherited one and two derived ones.
        private static IReadOnlyList<ChoiceRowRun> Line() => new[]
        {
            new ChoiceRowRun("P2"),
            new ChoiceRowRun("\u00d8", "900"),
            new ChoiceRowRun("cover ", "75 mm", FallbackKind.Inherited, "(the cover's words)"),
            new ChoiceRowRun("cage ", "14000 mm"),
            new ChoiceRowRun(string.Empty, "2 piles", FallbackKind.Derived, "(the count's words)"),
            new ChoiceRowRun("mass per pile ", "512.3 kg", FallbackKind.Derived, "(the mass's words)"),
        };

        // A row at dpi, width wide, in Clay light, the chosen'th mark chosen, with the line given.
        private static ChoiceRow Row(ChoiceRowLook look, int dpi, int width, IReadOnlyList<ChoiceRowRun> line,
                                     IReadOnlyList<string> marks = null, int chosen = 1)
        {
            marks = marks ?? new[] { "P1", "P2", "P3" };
            var row = new ChoiceRow("Pile type", WindowTheme.From(PackRegistry.ClayLight), dpi) { Look = look };
            row.SetChoices(marks.Select(m => new ChoiceRowItem(m)).ToList(), marks[chosen]);
            row.Bounds = new Rectangle(0, 0, width, 400);
            IntPtr unused = row.Handle;
            if (line != null) row.SetLine(line);
            row.PerformLayout();
            return row;
        }

        // Measured as the row measures its words: on a device context, where NoPadding holds. Without one, .NET Framework's
        // TextRenderer pads the words whatever the flags say: «P1» measured 25 px there, 16 here, at 14 px.
        private static int Measure(string text, Font font)
        {
            using (var surface = new Bitmap(1, 1))
            using (Graphics graphics = Graphics.FromImage(surface))
                return TextRenderer.MeasureText(graphics, text, font, Size.Empty, OneLine).Width;
        }

        private static Bitmap Print(Control choice)
        {
            var picture = new Bitmap(choice.Width, choice.Height);
            choice.DrawToBitmap(picture, new Rectangle(Point.Empty, choice.Size));
            return picture;
        }

        private static bool Same(Color a, Color b) => a.ToArgb() == b.ToArgb();

        // Ink: a pixel more than a quarter of the way from the fill to white, as the words are light on A's dark fill.
        private static bool Far(Color pixel, Color fill) =>
            Math.Abs(pixel.R - fill.R) + Math.Abs(pixel.G - fill.G) + Math.Abs(pixel.B - fill.B) > 3 * 64;
    }
}
