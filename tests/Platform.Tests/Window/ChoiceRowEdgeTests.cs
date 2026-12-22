using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.drawing;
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
                            int w = picture.Width, h = picture.Height, ring = RingPixels(DpiScale.Default);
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

        public static IEnumerable<object[]> RingCases() =>
            from look in new[] { ChoiceRowLook.A, ChoiceRowLook.B }
            from pack in new[] { "clay.light", "clay.dark", "supabase.light", "supabase.dark" }
            from dpi in new[] { DpiScale.Default, Dpi150 }
            select new object[] { look, pack, dpi };

        [Theory]
        [MemberData(nameof(RingCases))]
        public void The_keyboards_ring_has_the_canvas_halo_of_the_page_colour_inside_it(ChoiceRowLook look, string pack, int dpi)
        {
            // The row's ring and its band are the canvas's ring and halo (#149 -7800403240), 2 DIP each, as Supabase's toggle has
            // its ring 2 px out from the control with 2 px of the page's colour between them (focus-ring: ring-2, ring-offset-2,
            // ring-offset-background; utilities.css@86c813ec:196-198, toggle.tsx@86c813ec:10). Drawn inside the choice, the band
            // was 1 DIP, after WinUI's secondary focus border (stage 5 round 3, should fix 2); then the row typed its own 2s
            // beside the canvas's (round 4, should fix 2). The widths are read from the canvas here, as the row must read them.
            // In from each side's middle: the ring, the band, then the choice's own fill.
            Sta.Run(() =>
            {
                WindowTheme theme = WindowTheme.From(PackOf(pack));
                ChoiceRowColours c = theme.Choice;
                int ring = RingPixels(dpi), band = BandPixels(dpi);
                Color fill = look == ChoiceRowLook.A ? c.ChosenFill : c.Raised;
                using (Bitmap p = Focused(theme, look, "P2", dpi))
                {
                    int w = p.Width, h = p.Height;
                    var sides = new[]
                    {
                        ("top", (Func<int, Point>)(i => new Point(w / 2, i))),
                        ("bottom", (Func<int, Point>)(i => new Point(w / 2, h - 1 - i))),
                        ("left", (Func<int, Point>)(i => new Point(i, h / 2))),
                        ("right", (Func<int, Point>)(i => new Point(w - 1 - i, h / 2))),
                    };
                    foreach (var side in sides)
                        for (int i = 0; i <= ring + band; i++)
                        {
                            Point at = side.Item2(i);
                            Color expected = i < ring ? c.Focus : i < ring + band ? c.Background : fill;
                            Same(expected, p.GetPixel(at.X, at.Y), "P2 focused, " + i + " px in from its " + side.Item1 + " side");
                        }
                }
            });
        }

        // At 150 %, the scale the gallery's pictures are taken at: the row's Radius of 6 comes to 9, the ring's 2 to 3, and the
        // edge's 1 to 2. Each corner's arcs, the group's, the raised choice's, the ring's and the band's, are
        // round one centre, the radius in from both sides of the choice.
        private const int Dpi150 = 144;

        // The canvas's ring and halo (DrawingCanvas.FocusRingDip and FocusHaloDip, #149 -7800403240) in whole device pixels,
        // rounded half away from zero as the row rounds its own sizes (DpiScale.ToPixels): the row's ring and band are these
        // (stage 5 round 4, should fix 2). Read from the canvas's own values, a part of a DIP included, so a row that keeps
        // its own copy, or cuts a part off, fails here once the canvas changes.
        private static int RingPixels(int dpi) => Pixels(DrawingCanvas.FocusRingDip, dpi);

        private static int BandPixels(int dpi) => Pixels(DrawingCanvas.FocusHaloDip, dpi);

        private static int Pixels(float dip, int dpi) =>
            Math.Max(1, (int)Math.Round(dip * (double)dpi / DpiScale.Default, MidpointRounding.AwayFromZero));

        [Theory]
        [MemberData(nameof(PacksOfA))]
        public void In_A_the_chosen_fill_stays_inside_the_groups_edge_at_the_lines_ends(string pack)
        {
            // A's edge was a pen half its width inside the group's shape, on the fill's radius: round a corner it lay inside the
            // fill's own outline, and the fill showed outside the edge (#545453 outside Clay light's #8C8B89 at 150 %, stage 5
            // round 3). Outside the edge's inner rim, the line's first choice is the same pixels chosen and at rest.
            Sta.Run(() =>
            {
                WindowTheme theme = WindowTheme.From(PackOf(pack));
                int r = DpiScale.ToPixels(6, Dpi150), edge = DpiScale.ToPixels(1, Dpi150);
                using (Bitmap chosen = FirstChoice(theme, ChoiceRowLook.A, "P1", false))
                using (Bitmap rest = FirstChoice(theme, ChoiceRowLook.A, "P2", false))
                    foreach (Point p in Corners(chosen, r, d => d >= r - edge + 0.71, false))
                        Near(rest.GetPixel(p.X, p.Y), chosen.GetPixel(p.X, p.Y), "P1 chosen, against P1 at rest, at " + p);
            });
        }

        [Theory]
        [MemberData(nameof(PacksOfA))]
        public void In_B_the_band_hides_the_raised_choices_edge_at_its_corners(string pack)
        {
            // B's band lay on the raised choice's edge, a pen half its width inside the choice's shape: round a corner the edge
            // reached further in than the band, and an arc of it showed inside the band (#A9A9A4 on Clay light's white choice
            // at 150 %, stage 5 round 3). Inside the ring there is only the band and the choice's face.
            Sta.Run(() =>
            {
                WindowTheme theme = WindowTheme.From(PackOf(pack));
                ChoiceRowColours c = theme.Choice;
                int r = DpiScale.ToPixels(6, Dpi150), ring = RingPixels(Dpi150);
                using (Bitmap focused = FirstChoice(theme, ChoiceRowLook.B, "P1", true))
                    foreach (Point p in Corners(focused, r, d => d <= r - ring - 0.71, true))
                        Between(c.Background, c.Raised, focused.GetPixel(p.X, p.Y), "P1 focused, inside its ring, at " + p);
            });
        }

        // The line's first choice, P1, at 150 %, with the type given chosen: at rest, or with the keyboard's focus and its cues.
        private static Bitmap FirstChoice(WindowTheme theme, ChoiceRowLook look, string chosen, bool focused)
        {
            using (var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 640, 240) })
            using (var row = new ChoiceRow("Pile type", theme, Dpi150) { Look = look, Dock = DockStyle.Fill })
            {
                row.SetChoices(new[] { "P1", "P2", "P3" }.Select(m => new ChoiceRowItem(m)).ToList(), chosen);
                RadioButton first = row.Buttons[0];
                if (!focused)
                {
                    row.Bounds = new Rectangle(0, 0, 600, 160);
                    IntPtr unused = row.Handle;
                    row.PerformLayout();
                    return Print(first);
                }
                form.Controls.Add(row);
                form.Show();
                Application.DoEvents();
                Assert.True(first.Focus(), "P1 takes the keyboard's focus");
                SendMessage(first.Handle, WM_UPDATEUISTATE, (IntPtr)((UISF_HIDEFOCUS << 16) | UIS_CLEAR), IntPtr.Zero);
                Application.DoEvents();
                return Print(first);
            }
        }

        // The choice marked, chosen, with the keyboard's focus and its cues, at the DPI given.
        private static Bitmap Focused(WindowTheme theme, ChoiceRowLook look, string mark, int dpi)
        {
            using (var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 640, 240) })
            using (var row = new ChoiceRow("Pile type", theme, dpi) { Look = look, Dock = DockStyle.Fill })
            {
                row.SetChoices(new[] { "P1", "P2", "P3" }.Select(m => new ChoiceRowItem(m)).ToList(), mark);
                form.Controls.Add(row);
                form.Show();
                Application.DoEvents();
                RadioButton choice = row.Buttons.Single(b => b.Text == mark);
                Assert.True(choice.Focus(), mark + " takes the keyboard's focus");
                SendMessage(choice.Handle, WM_UPDATEUISTATE, (IntPtr)((UISF_HIDEFOCUS << 16) | UIS_CLEAR), IntPtr.Zero);
                Application.DoEvents();
                return Print(choice);
            }
        }

        // The pixels of a choice's corners, each corner's square the radius wide, whose centres lie at a distance from that
        // corner's arc centre that keep allows: the two on the left, or all four.
        private static IEnumerable<Point> Corners(Bitmap b, int r, Func<double, bool> keep, bool all)
        {
            var centres = new List<Point> { new Point(r, r), new Point(r, b.Height - r) };
            if (all) centres.AddRange(new[] { new Point(b.Width - r, r), new Point(b.Width - r, b.Height - r) });
            foreach (Point o in centres)
            {
                int left = o.X == r ? 0 : o.X, top = o.Y == r ? 0 : o.Y;
                for (int x = left; x < left + r; x++)
                    for (int y = top; y < top + r; y++)
                    {
                        double dx = x + 0.5 - o.X, dy = y + 0.5 - o.Y;
                        if (keep(Math.Sqrt(dx * dx + dy * dy))) yield return new Point(x, y);
                    }
            }
        }

        // Two drawings of the same outline: within two levels in each channel.
        private static void Near(Color expected, Color seen, string where) =>
            Assert.True(Math.Abs(expected.R - seen.R) <= 2 && Math.Abs(expected.G - seen.G) <= 2 && Math.Abs(expected.B - seen.B) <= 2,
                where + ": #" + (seen.ToArgb() & 0xFFFFFF).ToString("X6") + ", not #" + (expected.ToArgb() & 0xFFFFFF).ToString("X6"));

        // A blend of two colours only: each channel between theirs, give or take a level.
        private static void Between(Color one, Color other, Color seen, string where)
        {
            Func<int, int, int, bool> within = (a, b, s) => s >= Math.Min(a, b) - 1 && s <= Math.Max(a, b) + 1;
            Assert.True(within(one.R, other.R, seen.R) && within(one.G, other.G, seen.G) && within(one.B, other.B, seen.B),
                where + ": #" + (seen.ToArgb() & 0xFFFFFF).ToString("X6") + ", not a blend of #" + (one.ToArgb() & 0xFFFFFF).ToString("X6") +
                " and #" + (other.ToArgb() & 0xFFFFFF).ToString("X6"));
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
