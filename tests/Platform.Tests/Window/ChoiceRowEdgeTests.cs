using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.window;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The row's edges at 100 % (#1299 stage 5, must fix 2). A 1-px pen half a pixel inside a shape was spread over two
    /// rows of pixels by halves, so A's edge came to 1.69-1.83:1 and B's to 1.87-2.50:1, under WCAG 1.4.11's 3:1. Drawn with
    /// <c>PixelOffsetMode.Half</c>, each edge is one whole pixel in its own colour, so its contrast is the colour's own:
    /// read here from the choices as Windows prints them, through the middle of each edge, away from the corners.
    /// </summary>
    public class ChoiceRowEdgeTests
    {
        public static IEnumerable<object[]> Packs()
        {
            foreach (ChoiceRowLook look in new[] { ChoiceRowLook.A, ChoiceRowLook.B })
                foreach (string pack in new[] { "clay.light", "clay.dark", "supabase.light", "supabase.dark" })
                    yield return new object[] { look, pack };
        }

        [Theory]
        [MemberData(nameof(Packs))]
        public void Each_edge_is_one_whole_pixel_in_its_own_colour_at_100_percent(ChoiceRowLook look, string pack)
        {
            Sta.Run(() =>
            {
                WindowTheme theme = WindowTheme.From(PackOf(pack));
                ChoiceRowColours c = theme.Choice;
                using (var row = new ChoiceRow("Pile type", theme, DpiScale.Default) { Look = look })
                {
                    row.SetChoices(new[] { "P1", "P2", "P3" }.Select(m => new ChoiceRowItem(m)).ToList(), "P1");
                    row.Bounds = new Rectangle(0, 0, 600, 100);
                    IntPtr unused = row.Handle;
                    row.PerformLayout();

                    if (look == ChoiceRowLook.A)
                    {
                        // A's group edge, across the top of P3 (at rest: the page inside), and down the left of P1 (chosen: its fill inside).
                        using (Bitmap p3 = Print(row.Buttons[2]))
                            Crisp(Column(p3, p3.Width / 2), c.Edge, null, c.Background, "A's top edge over P3");
                        using (Bitmap p1 = Print(row.Buttons[0]))
                            Crisp(Line(p1, p1.Height / 2), c.Edge, null, c.ChosenFill, "A's left edge beside P1");
                    }
                    else
                    {
                        // B's chosen choice is raised Inset inside its track, its edge round it: the track outside, the card inside.
                        using (Bitmap p1 = Print(row.Buttons[0]))
                        {
                            Crisp(Column(p1, p1.Width / 2), c.RaisedEdge, c.Track, c.Raised, "B's top edge round P1");
                            Crisp(Line(p1, p1.Height / 2), c.RaisedEdge, c.Track, c.Raised, "B's left edge round P1");
                        }
                    }
                }
            });
        }

        public static IEnumerable<object[]> Looks() =>
            new[] { ChoiceRowLook.A, ChoiceRowLook.B, ChoiceRowLook.C }.Select(look => new object[] { look });

        [Theory]
        [MemberData(nameof(Looks))]
        public void A_choice_is_never_narrower_than_it_is_high(ChoiceRowLook look)
        {
            // WCAG 2.2's 2.5.8 asks a target of 24 by 24 at least, and A's and B's choices touch, so no spacing makes up for a
            // narrow one: a one-letter mark made a choice 19 to 23 wide (stage 5 round 2, should fix 2).
            Sta.Run(() =>
            {
                using (var row = new ChoiceRow("Pile type", WindowTheme.From(PackRegistry.ClayLight), DpiScale.Default) { Look = look })
                {
                    row.SetChoices(new[] { "I", "1", "B", "P12" }.Select(m => new ChoiceRowItem(m)).ToList(), "I");
                    row.Bounds = new Rectangle(0, 0, 600, 100);
                    IntPtr unused = row.Handle;
                    row.PerformLayout();

                    Assert.All(row.Buttons, b => Assert.True(b.Height >= 24 && b.Width >= b.Height, b.Text + " is " + b.Width + " by " + b.Height));
                }
            });
        }

        private static Pack PackOf(string id)
        {
            switch (id)
            {
                case "clay.light": return PackRegistry.ClayLight;
                case "clay.dark": return PackRegistry.ClayDark;
                case "supabase.light": return PackRegistry.SupabaseLight;
                case "supabase.dark": return PackRegistry.SupabaseDark;
                default: throw new ArgumentOutOfRangeException(nameof(id), id, null);
            }
        }

        private static Bitmap Print(Control choice)
        {
            var picture = new Bitmap(choice.Width, choice.Height);
            choice.DrawToBitmap(picture, new Rectangle(Point.Empty, choice.Size));
            return picture;
        }

        private static List<Color> Column(Bitmap b, int x) => Enumerable.Range(0, b.Height / 2).Select(y => b.GetPixel(x, y)).ToList();

        private static List<Color> Line(Bitmap b, int y) => Enumerable.Range(0, Math.Min(b.Width / 2, 12)).Select(x => b.GetPixel(x, y)).ToList();

        // From the outside in: whatever is outside the edge (the colour given, if one is), then exactly one pixel of the edge's
        // colour, then the colour inside it. A blend on either side of the edge is a pixel of neither.
        private static void Crisp(List<Color> run, Color edge, Color? outside, Color inside, string where)
        {
            string seen = string.Join(" ", run.Select(p => "#" + (p.ToArgb() & 0xFFFFFF).ToString("X6")));
            int at = run.FindIndex(p => p.ToArgb() == edge.ToArgb());
            Assert.True(at >= 0, where + ": no pixel of the edge's own colour #" + (edge.ToArgb() & 0xFFFFFF).ToString("X6") + " in " + seen);
            Assert.True(at + 1 < run.Count && run[at + 1].ToArgb() == inside.ToArgb(), where + ": the edge is not one pixel, then the inside: " + seen);
            if (outside.HasValue)
                Assert.True(at > 0 && run.Take(at).All(p => p.ToArgb() == outside.Value.ToArgb()), where + ": a blend outside the edge: " + seen);
        }
    }
}
