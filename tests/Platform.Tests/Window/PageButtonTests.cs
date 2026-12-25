using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>The pages' button (#1887 row 2): the pack's colours at rest, lit, disabled and focused, whole at every DPI.</summary>
    public class PageButtonTests
    {
        public static IEnumerable<object[]> Looks() =>
            from pack in PackRegistry.All where pack.Id.StartsWith("clay") || pack.Id.StartsWith("supabase")
            from kind in new[] { ButtonEmphasis.Secondary, ButtonEmphasis.Primary, ButtonEmphasis.Destructive }
            from small in new[] { false, true }
            where !small || kind == ButtonEmphasis.Secondary
            select new object[] { pack.Id, kind, small };

        private static void With(WindowTheme theme, ButtonEmphasis kind, bool small, int dpi, Action<Panel, PageButton> act)
        {
            using (var ground = new Panel { Size = new Size(600, 200), BackColor = theme.Background })
            using (var font = new Font("Segoe UI", 9.5f * dpi / 72f, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                var button = new PageButton(theme, dpi, kind, small, small ? "plus" : null) { Text = "Add pile type", Font = font };
                ground.Controls.Add(button);
                button.Size = button.PreferredSize;
                act(ground, button);
            }
        }

        private static void Tell(PageButton button, string what, EventArgs e) =>
            typeof(Control).GetMethod(what, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(button, new object[] { e });

        private static Bitmap Drawn(Control button)
        {
            var picture = new Bitmap(button.Width, button.Height);
            button.DrawToBitmap(picture, new Rectangle(Point.Empty, button.Size));
            return picture;
        }

        [Theory]
        [MemberData(nameof(Looks))]
        public void It_is_drawn_in_the_packs_colours_its_words_readable_and_lit_under_the_pointer_and_while_pressed(string id, ButtonEmphasis kind, bool small)
        {
            Pack pack = PackRegistry.All.Single(p => p.Id == id);
            var tokens = new WinFormsColors(pack.Colors);
            With(WindowTheme.From(pack), kind, small, 96, (ground, button) =>
            {
                button.Colours(out Color fill, out Color edge, out Color words);
                Color rest = kind == ButtonEmphasis.Primary ? tokens.Primary : kind == ButtonEmphasis.Destructive ? tokens.Destructive300 : tokens.Card;
                Assert.Equal(small ? ground.BackColor.ToArgb() : PackColours.Over(ground.BackColor, rest).ToArgb(), fill.ToArgb());
                Assert.Equal(kind == ButtonEmphasis.Secondary && !small, edge != fill);
                Assert.True(PackColours.ContrastRatio(words, fill) >= 4.5, "at rest: " + PackColours.ContrastRatio(words, fill));
                using (Bitmap picture = Drawn(button))
                {
                    // Inside the box, over the words; outside it, its ground.
                    Assert.Equal(fill.ToArgb(), picture.GetPixel(button.Width / 2, PageButton.RingRoom + 3).ToArgb());
                    Assert.Equal(ground.BackColor.ToArgb(), picture.GetPixel(0, 0).ToArgb());
                }

                Tell(button, "OnMouseEnter", EventArgs.Empty);
                Lit(button, fill);
                Tell(button, "OnMouseLeave", EventArgs.Empty);
                Rests(button, fill);
                Tell(button, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, 5, 5, 0));
                Lit(button, fill);
                Tell(button, "OnMouseUp", new MouseEventArgs(MouseButtons.Left, 1, 5, 5, 0));
                Rests(button, fill);
                Tell(button, "OnKeyDown", new KeyEventArgs(Keys.Space));
                Lit(button, fill);
                Tell(button, "OnKeyUp", new KeyEventArgs(Keys.Space));
                Rests(button, fill);
            });
        }

        private static void Lit(PageButton button, Color rest)
        {
            button.Colours(out Color fill, out Color edge, out Color words);
            // Red words keep their fill and take a red edge.
            if (button.Kind == ButtonEmphasis.Destructive) Assert.NotEqual(rest.ToArgb(), edge.ToArgb());
            else Assert.NotEqual(rest.ToArgb(), fill.ToArgb());
            Assert.True(PackColours.ContrastRatio(words, fill) >= 4.5, "lit: " + PackColours.ContrastRatio(words, fill));
        }

        private static void Rests(PageButton button, Color rest)
        {
            button.Colours(out Color fill, out Color edge, out _);
            Assert.Equal(rest.ToArgb(), fill.ToArgb());
            if (button.Kind == ButtonEmphasis.Destructive) Assert.Equal(fill.ToArgb(), edge.ToArgb());
        }

        [Theory]
        [MemberData(nameof(Looks))]
        public void Disabled_it_is_plain_and_faint_and_no_longer_lit(string id, ButtonEmphasis kind, bool small)
        {
            WindowTheme theme = WindowTheme.From(PackRegistry.All.Single(p => p.Id == id));
            With(theme, kind, small, 96, (ground, button) =>
            {
                Tell(button, "OnMouseEnter", EventArgs.Empty);
                button.Enabled = false;
                button.Colours(out Color fill, out _, out Color words);
                button.Kind = ButtonEmphasis.Secondary;
                button.Colours(out Color plain, out _, out Color plainWords);
                Assert.Equal(plain.ToArgb(), fill.ToArgb());
                Assert.Equal(plainWords.ToArgb(), words.ToArgb());
                button.Enabled = true;
                button.Colours(out Color enabled, out _, out Color enabledWords);
                Assert.Equal(plain.ToArgb(), enabled.ToArgb());
                Assert.True(PackColours.ContrastRatio(words, fill) < PackColours.ContrastRatio(enabledWords, enabled));
            });
        }

        // Holds the keyboard as far as its drawing asks: another test's window can take the real focus.
        private sealed class HeldButton : PageButton
        {
            internal bool Cues;

            internal HeldButton(WindowTheme theme) : base(theme, 96, ButtonEmphasis.Primary) { }

            public override bool Focused => true;

            protected override bool ShowFocusCues => Cues;
        }

        [Theory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("supabase.light")]
        [InlineData("supabase.dark")]
        public void Reached_by_the_keys_it_has_the_packs_ring_clear_of_its_box(string id)
        {
            WindowTheme theme = WindowTheme.From(PackRegistry.All.Single(p => p.Id == id));
            using (var ground = new Panel { BackColor = theme.Background })
            using (var button = new HeldButton(theme) { Text = "Add pile type" })
            {
                ground.Controls.Add(button);
                button.Size = button.PreferredSize;
                int middle = button.Height / 2;
                foreach (bool cues in new[] { false, true })
                {
                    button.Cues = cues;
                    using (Bitmap picture = Drawn(button))
                    {
                        Color ring = cues ? theme.Focus : theme.Background;
                        Assert.Equal(ring.ToArgb(), picture.GetPixel(0, middle).ToArgb());
                        // The box and its ring end one pixel short of the control, as the message card's do.
                        Assert.Equal(ring.ToArgb(), picture.GetPixel(button.Width - 2, middle).ToArgb());
                        // Two of the ground's pixels part it from the box.
                        Assert.Equal(theme.Background.ToArgb(), picture.GetPixel(1, middle).ToArgb());
                        Assert.Equal(theme.Background.ToArgb(), picture.GetPixel(2, middle).ToArgb());
                    }
                }
                Assert.True(PackColours.ContrastRatio(theme.Focus, theme.Background) >= 3, id);
            }
        }

        [Fact]
        public void In_a_contrast_theme_it_takes_Windows_colours_and_a_primary_is_plain()
        {
            With(WindowTheme.Contrast(), ButtonEmphasis.Primary, false, 96, (ground, button) =>
            {
                button.Colours(out Color fill, out Color edge, out Color words);
                Assert.Equal(new[] { SystemColors.ButtonFace, SystemColors.WindowText, SystemColors.ControlText }, new[] { fill, edge, words });
            });
        }

        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        [InlineData(192)]
        public void Its_words_and_glyph_are_whole_inside_its_box(int dpi)
        {
            foreach (bool small in new[] { false, true })
                With(WindowTheme.From(PackRegistry.ClayLight), ButtonEmphasis.Secondary, small, dpi, (ground, button) =>
                {
                    button.Colours(out Color fill, out _, out _);
                    int side = DpiScaleOf(small ? 8 : 12, dpi) + DpiScaleOf(PageButton.RingRoom, dpi);
                    using (Bitmap picture = Drawn(button))
                        for (int y = DpiScaleOf(PageButton.RingRoom + 7, dpi); y < button.Height - DpiScaleOf(PageButton.RingRoom + 7, dpi); y++)
                            foreach (int x in Enumerable.Range(DpiScaleOf(PageButton.RingRoom, dpi) + 3, side - DpiScaleOf(PageButton.RingRoom, dpi) - 5))
                            {
                                Assert.Equal(fill.ToArgb(), picture.GetPixel(x, y).ToArgb());
                                Assert.Equal(fill.ToArgb(), picture.GetPixel(button.Width - 1 - x, y).ToArgb());
                            }
                    Assert.True(button.Height >= DpiScaleOf(small ? 26 : 30, dpi));
                });
        }

        private static int DpiScaleOf(int logical, int dpi) => (int)Math.Round(logical * dpi / 96.0);
    }
}
