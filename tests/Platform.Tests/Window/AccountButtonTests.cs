using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// W-S6 part 2c (#807): B2, the account button at the sidebar's foot. It shows who is signed in as "name · plan" beside
    /// a round avatar with the name's first letter, or the product's mark and name where nobody is (the window study's B2
    /// row); it is inactive with its reason until part 5 gives it the account menu G4 (#267); at 48 it shows its avatar
    /// alone; its foot and the 1-pixel line over it are as tall as the status line (#1027). No window is shown.
    /// </summary>
    public partial class WindowPartsTests
    {
        private static readonly ShellAccount Fixture = new ShellAccount("Fixture User", "Premium");

        private static Sidebar NewSidebar() => new Sidebar(Dark, new ButtonPart("B1a", id => null), new ButtonPart("B2", id => null));

        [Fact]
        public void B2_holds_the_account_place_inactive_with_its_reason_until_G4()
        {
            using (Sidebar sidebar = NewSidebar())
            {
                sidebar.ShowAccount(new ShellViewInfo("RebarX", null, "Piles.xlsx", Fixture));

                ToolStripItem item = Assert.Single(sidebar.Foot.Items.Cast<ToolStripItem>());
                Assert.IsAssignableFrom<ToolStripDropDownButton>(item);
                Assert.Equal(WindowButtons.AccountId, item.Name);
                Assert.False(item.Enabled);
                Assert.Equal("Account: Fixture User \u00B7 Premium", item.AccessibleName);
                Assert.Equal(WindowWords.NotDecided, item.AccessibleDescription);
                Assert.Equal("Account: Fixture User \u00B7 Premium\n" + WindowWords.NotDecided, item.ToolTipText);
                // Nothing in the foot acts yet, so Tab and F6 do not stop on it.
                Assert.False(sidebar.Foot.TabStop);
            }
        }

        [Fact]
        public void B2_shows_name_and_plan_the_name_alone_or_the_product_where_nobody_is_signed_in()
        {
            using (Sidebar sidebar = NewSidebar())
            {
                AccountButton account = sidebar.Account;

                sidebar.ShowAccount(new ShellViewInfo("RebarX", null, "Piles.xlsx", Fixture));
                Assert.Equal("Fixture User \u00B7 Premium", account.Text);

                sidebar.ShowAccount(new ShellViewInfo("RebarX", null, "Piles.xlsx", new ShellAccount("Fixture User", null)));
                Assert.Equal("Fixture User", account.Text);

                sidebar.ShowAccount(new ShellViewInfo("RebarX", null, "Piles.xlsx"));
                Assert.Equal("RebarX", account.Text);
                Assert.Equal("Account: RebarX", account.AccessibleName);
            }
        }

        [Fact]
        public void Before_the_content_is_shown_B2_names_no_one()
        {
            using (Sidebar sidebar = NewSidebar())
            {
                Assert.Equal("", sidebar.Account.Text);
                Assert.Equal("Account", sidebar.Account.AccessibleName);
                Assert.NotNull(sidebar.Account.Image);
            }
        }

        [Theory]
        [InlineData("Fixture User", "F")]
        [InlineData("  fixture user ", "F")]
        [InlineData("\u0645\u062D\u0645\u062F", "\u0645")]
        [InlineData("\uD83D\uDE00 smile", "\uD83D\uDE00")]
        [InlineData("e\u0301tienne", "E\u0301")]
        [InlineData("   ", "")]
        [InlineData(null, "")]
        public void The_avatar_takes_the_first_whole_letter_upper_cased(string text, string letter)
        {
            Assert.Equal(letter, AccountButton.FirstLetter(text));
        }

        [Fact]
        public void Where_nobody_is_signed_in_the_mark_is_the_product_s_glyph_or_its_first_letter()
        {
            using (Sidebar sidebar = NewSidebar())
            {
                sidebar.ShowAccount(new ShellViewInfo("RebarX", "\u25C6", "Piles.xlsx"));
                Assert.Equal("RebarX", sidebar.Account.Text);
                Assert.Equal("\u25C6", AccountButton.FirstLetter("\u25C6"));
            }
        }

        [Fact]
        public void B2_shows_its_words_and_chevron_while_open_and_its_avatar_alone_at_48()
        {
            using (Sidebar sidebar = NewSidebar())
            {
                sidebar.ShowAccount(new ShellViewInfo("RebarX", null, "Piles.xlsx", Fixture));
                sidebar.Bounds = new Rectangle(0, 0, 320, 600);
                sidebar.PerformLayout();
                AccountButton account = sidebar.Account;
                Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, account.DisplayStyle);
                Assert.True(account.ShowDropDownArrow);
                Assert.False(account.Compact);
                Assert.Equal(new Size(320 - 2 * 8, 32), account.Size);
                Assert.Equal(new Padding(8, 0, 8, 0), account.Padding);

                sidebar.SetCompact(true);
                sidebar.Bounds = new Rectangle(0, 0, 48, 600);
                sidebar.PerformLayout();
                Assert.Equal(ToolStripItemDisplayStyle.Image, account.DisplayStyle);
                Assert.False(account.ShowDropDownArrow);
                Assert.True(account.Compact);
                Assert.Equal(new Size(32, 32), account.Size);
                Assert.Equal(ContentAlignment.MiddleCenter, account.ImageAlign);

                sidebar.SetCompact(false);
                Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, account.DisplayStyle);
                Assert.True(account.ShowDropDownArrow);
            }
        }

        // B2's foot and its line are as tall as E, the status line, so the line over B2 and E's line meet in one across the
        // window (the owner's finding, #1027): E is 40 at the DPI with its line inside it, and the line is one physical pixel.
        [Theory]
        [InlineData(96, 39, 32, 20)]
        [InlineData(120, 49, 40, 25)]
        [InlineData(144, 59, 48, 30)]
        [InlineData(192, 79, 64, 40)]
        public void B2_s_foot_and_its_line_are_as_tall_as_the_status_line(int dpi, int foot, int row, int avatar)
        {
            using (Sidebar sidebar = NewSidebar())
            {
                sidebar.ShowAccount(new ShellViewInfo("RebarX", null, "Piles.xlsx", Fixture));
                sidebar.Bounds = new Rectangle(0, 0, 480, 900);
                sidebar.ApplyDpi(dpi);
                sidebar.PerformLayout();

                Assert.Equal(foot, sidebar.Foot.Height);
                Assert.Equal(row, sidebar.Account.Height);
                Assert.Equal(new Size(avatar, avatar), sidebar.Account.Image.Size);
                Assert.Equal(sidebar.ClientSize.Height, sidebar.Foot.Bottom);
                Control line = sidebar.Controls["B2 line"];
                Assert.Equal(1, line.Height);
                Assert.Equal(sidebar.Foot.Top, line.Bottom);
                Assert.True(sidebar.Pages.Bottom <= line.Top);
                Assert.Equal(Dark.Border, line.BackColor);
                Assert.Equal(DpiScale.ToPixels(WindowSizes.StatusLineHeight, dpi), sidebar.Foot.Height + line.Height);
                // The button sits in the middle of the foot: the 32 row with equal room above and below.
                Assert.Equal((foot - row) / 2, sidebar.Foot.Padding.Top);
            }
        }

        // WinForms' own layout dropped the avatar when the words were too long for the row (caught in 2c's pictures): the words
        // are placed after the avatar instead, so it draws whatever their length, and the words end before the chevron.
        [Theory]
        [InlineData("Fixture User", "Premium")]
        [InlineData("Fixture: a registered name long enough to need the ellipsis", "Premium (Unverified)")]
        public void The_avatar_draws_however_long_the_words(string name, string plan)
        {
            using (Sidebar sidebar = NewSidebar())
            {
                sidebar.ShowAccount(new ShellViewInfo("RebarX", null, "Piles.xlsx", new ShellAccount(name, plan)));
                sidebar.Bounds = new Rectangle(0, 0, 320, 600);
                IntPtr unused = sidebar.Handle;
                sidebar.PerformLayout();
                ToolStrip foot = sidebar.Foot;
                using (var picture = new Bitmap(foot.Width, foot.Height))
                {
                    foot.DrawToBitmap(picture, new Rectangle(Point.Empty, foot.Size));
                    Rectangle item = sidebar.Account.Bounds;
                    // Inside the avatar, clear of its letter: the item's padding 8, then 4 into the 20 circle, at its middle height.
                    Color middle = picture.GetPixel(item.Left + 8 + 4, item.Top + item.Height / 2);
                    Assert.Equal(Dark.AvatarFill.ToArgb(), middle.ToArgb());

                    // The words and the chevron, against the same drawing made by hand (the #922 gate, tests SHOULD-1): the words
                    // start WordsGap after the avatar with no padding, end in an ellipsis ChevronGap before the chevron, and the
                    // inactive chevron is Lucide's chevron-down in IconDisabled, its right edge on the button's right padding.
                    AccountButton account = sidebar.Account;
                    Color back = picture.GetPixel(item.Left + 1, item.Top + 1);
                    var chevron = new Rectangle(account.Width - account.Padding.Right - LucideIcons.Size, (account.Height - LucideIcons.Size) / 2,
                        LucideIcons.Size, LucideIcons.Size);
                    int left = account.AvatarPlace.Right + AccountButton.WordsGap;
                    var words = new Rectangle(left, 0, chevron.Left - AccountButton.ChevronGap - left, account.Height);
                    using (var expected = new Bitmap(account.Width, account.Height))
                    {
                        using (Graphics g = Graphics.FromImage(expected))
                        {
                            g.Clear(back);
                            TextRenderer.DrawText(g, account.Text, account.Font, words, Dark.InactiveForeground,
                                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                            using (Bitmap glyph = LucideIcons.Draw("chevron-down", Dark.IconDisabled, 96))
                                g.DrawImage(glyph, chevron.X, chevron.Y, glyph.Width, glyph.Height);
                        }
                        var band = new Rectangle(account.AvatarPlace.Right, 0, account.Width - account.AvatarPlace.Right, account.Height);
                        // Ink against ink: ClearType blends a glyph's edge a little differently in DrawToBitmap than in a memory
                        // bitmap, so the pixels drawn are compared, not their exact colours.
                        Assert.Equal(0, DifferingInk(picture, item.Location, expected, band, back));
                        // Their colours (tests round 2, SHOULD-1): the chevron is a bitmap copied as it is, so pixel for pixel; the
                        // words are ClearType, so their brightest ink, which is the inactive colour's, within a blend's few levels.
                        Assert.Equal(0, Differing(picture, item.Location, expected, chevron));
                        Assert.InRange(BrightestInk(picture, item.Location, words, back) - BrightestInk(expected, Point.Empty, words, back), -12, 12);
                        Assert.True(Differing(expected, Point.Empty, BlankOf(expected.Size, back), words) > 0, "the words drew nothing");
                        Assert.True(Differing(expected, Point.Empty, BlankOf(expected.Size, back), chevron) > 0, "the chevron drew nothing");
                    }
                }
            }
        }

        // How many pixels of region in expected differ from the same region of actual, offset by at.
        private static int Differing(Bitmap actual, Point at, Bitmap expected, Rectangle region)
        {
            int count = 0;
            for (int y = region.Top; y < region.Bottom; y++)
                for (int x = region.Left; x < region.Right; x++)
                    if (actual.GetPixel(at.X + x, at.Y + y).ToArgb() != expected.GetPixel(x, y).ToArgb()) count++;
            return count;
        }

        // How many pixels of region are ink (not back) in one picture and not in the other.
        private static int DifferingInk(Bitmap actual, Point at, Bitmap expected, Rectangle region, Color back)
        {
            int count = 0, plain = back.ToArgb();
            for (int y = region.Top; y < region.Bottom; y++)
                for (int x = region.Left; x < region.Right; x++)
                    if ((actual.GetPixel(at.X + x, at.Y + y).ToArgb() != plain) != (expected.GetPixel(x, y).ToArgb() != plain)) count++;
            return count;
        }

        // The highest brightness of any pixel in region that is not back.
        private static int BrightestInk(Bitmap picture, Point at, Rectangle region, Color back)
        {
            int best = 0, plain = back.ToArgb();
            for (int y = region.Top; y < region.Bottom; y++)
                for (int x = region.Left; x < region.Right; x++)
                {
                    Color c = picture.GetPixel(at.X + x, at.Y + y);
                    if (c.ToArgb() != plain) best = Math.Max(best, (c.R + c.G + c.B) / 3);
                }
            return best;
        }

        private static Bitmap BlankOf(Size size, Color back)
        {
            var blank = new Bitmap(size.Width, size.Height);
            using (Graphics g = Graphics.FromImage(blank)) g.Clear(back);
            return blank;
        }

        [Theory]
        [InlineData("Fixture User", null, "F")]
        [InlineData(null, "\u25C6", "\u25C6")]
        [InlineData(null, null, "R")]
        public void The_avatar_shows_the_name_s_letter_or_the_product_s_mark_in_the_inactive_ink(string name, string glyph, string mark)
        {
            // The #922 gate, tests SHOULD-2: the letter Put picks, and the ink it draws it in while B2 is inactive.
            using (Sidebar sidebar = NewSidebar())
            {
                ShellAccount account = name == null ? null : new ShellAccount(name, "Premium");
                sidebar.ShowAccount(new ShellViewInfo("RebarX", glyph, "Piles.xlsx", account));
                Assert.Equal(mark, sidebar.Account.Mark);
                var image = (Bitmap)sidebar.Account.Image;
                using (Bitmap expected = AccountButton.DrawAvatar(mark, Dark, Dark.InactiveForeground, 96))
                    Assert.Equal(0, Differing(image, Point.Empty, expected, new Rectangle(Point.Empty, expected.Size)));
            }
        }

        [Fact]
        public void The_avatar_is_a_circle_in_the_card_fill_with_a_border_edge_and_clear_corners()
        {
            using (Bitmap avatar = AccountButton.DrawAvatar("", Dark, Dark.Foreground, 96))
            {
                Assert.Equal(new Size(20, 20), avatar.Size);
                Assert.Equal(0, avatar.GetPixel(0, 0).A);
                Assert.Equal(0, avatar.GetPixel(19, 19).A);
                Assert.Equal(Dark.AvatarFill.ToArgb(), avatar.GetPixel(10, 10).ToArgb());
                // The 1-pixel border runs round the edge, smoothed into the fill: something is drawn at the top, and it is not
                // the fill alone.
                Color top = avatar.GetPixel(10, 0);
                Assert.True(top.A > 0);
                Assert.NotEqual(Dark.AvatarFill.ToArgb(), top.ToArgb());
            }
        }

        [Fact]
        public void The_avatar_fill_is_the_pack_s_card_and_Windows_window_colour_in_a_contrast_theme()
        {
            Pack pack = PackRegistry.ClayLight;
            var colours = new WinFormsColors(pack.Colors);
            Assert.Equal(PackColours.Over(colours.Background, colours.Card).ToArgb(), WindowTheme.From(pack).AvatarFill.ToArgb());
            Assert.Equal(SystemColors.Window, WindowTheme.Contrast().AvatarFill);
        }

        [Fact]
        public void The_view_shows_the_account_at_the_open_and_the_new_one_at_a_redraw()
        {
            var bodies = new PageBodies { Drawn = RebarX() };
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Dark, new DrawnFrameTests.FakeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                view.Show(RebarX(), bodies, new ShellViewInfo("RebarX", null, "Piles.xlsx", Fixture));
                AccountButton account = SidebarOf(view).Account;
                Assert.Equal("Fixture User \u00B7 Premium", account.Text);

                view.Redraw(new ShellViewInfo("RebarX", null, "Piles.xlsx", new ShellAccount("Fixture User", "Premium (Grace)")));
                Assert.Equal("Fixture User \u00B7 Premium (Grace)", account.Text);

                view.Redraw(new ShellViewInfo("RebarX", null, "Piles.xlsx"));
                Assert.Equal("RebarX", account.Text);
            }
        }
    }
}
