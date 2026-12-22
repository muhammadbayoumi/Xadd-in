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

        public static IEnumerable<object[]> PacksOfA() =>
            new[] { "clay.light", "clay.dark", "supabase.light", "supabase.dark" }.Select(pack => new object[] { pack });

        [Theory]
        [MemberData(nameof(PacksOfA))]
        public void The_keyboards_ring_follows_the_choices_own_corners_in_A(string pack)
        {
            // A's chosen fill is its part of the group: square where it touches the next choice, rounded only at the line's
            // ends. A ring rounded at every corner left the fill's square corners showing outside it, two or three pixels of
            // the text colour beside P2 (stage 5 round 3). The ring, and the band inside it, follow the choice's own corners.
            Sta.Run(() =>
            {
                WindowTheme theme = WindowTheme.From(PackOf(pack));
                ChoiceRowColours c = theme.Choice;
                using (var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 640, 160) })
                using (var row = new ChoiceRow("Pile type", theme, DpiScale.Default) { Look = ChoiceRowLook.A, Dock = DockStyle.Fill })
                {
                    row.SetChoices(new[] { "P1", "P2", "P3" }.Select(m => new ChoiceRowItem(m)).ToList(), "P2");
                    form.Controls.Add(row);
                    form.Show();
                    Application.DoEvents();
                    foreach (string chosen in new[] { "P2", "P1" })
                    {
                        RadioButton choice = row.Buttons.Single(b => b.Text == chosen);
                        choice.Checked = true;
                        Assert.True(choice.Focus(), chosen + " takes the keyboard's focus");
                        SendMessage(choice.Handle, WM_UPDATEUISTATE, (IntPtr)((UISF_HIDEFOCUS << 16) | UIS_CLEAR), IntPtr.Zero);
                        Application.DoEvents();
                        using (Bitmap picture = Print(choice))
                        {
                            int w = picture.Width, h = picture.Height, ring = 2;
                            bool first = chosen == "P1";
                            // Square corners: the ring's whole square, then the band's corner pixel inside it.
                            foreach (Point corner in new[] { new Point(w - 1, 0), new Point(w - 1, h - 1) }.Concat(first ? new Point[0] : new[] { new Point(0, 0), new Point(0, h - 1) }))
                            {
                                int sx = corner.X == 0 ? 1 : -1, sy = corner.Y == 0 ? 1 : -1;
                                for (int dx = 0; dx < ring; dx++)
                                    for (int dy = 0; dy < ring; dy++)
                                        Same(c.Focus, picture.GetPixel(corner.X + sx * dx, corner.Y + sy * dy), chosen + "'s ring at its square corner " + corner);
                                Same(c.Background, picture.GetPixel(corner.X + sx * ring, corner.Y + sy * ring), chosen + "'s band at its square corner " + corner);
                            }
                            // The line's first choice keeps the group's rounded corner on its left: the page outside it.
                            if (first)
                                Same(c.Background, picture.GetPixel(0, 0), "P1's rounded corner, at the line's start");
                        }
                    }
                }
            });
        }

        private const int WM_UPDATEUISTATE = 0x0128;
        private const int UIS_CLEAR = 2;
        private const int UISF_HIDEFOCUS = 1;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private static void Same(Color expected, Color seen, string where) =>
            Assert.True(expected.ToArgb() == seen.ToArgb(), where + ": #" + (seen.ToArgb() & 0xFFFFFF).ToString("X6") + ", not #" + (expected.ToArgb() & 0xFFFFFF).ToString("X6"));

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
