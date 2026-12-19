using System.Linq;
using System.Windows.Forms;
using mbi.platform.window;
using mbi.window.core;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// W-S6 part 3 (#903): C, the open page's empty state and skeleton. A button of C reads its place's state and tells its
    /// reason as the window's other places do; the skeleton pulses as Supabase's animate-pulse only while Windows' «Animation effects» is on. No window is shown.
    /// </summary>
    public partial class WindowPartsTests
    {
        private static PageArea NewPage(bool animates = false) =>
            new PageArea(Dark, Dark.Page, new DrawnFrameTests.FakeApi { Animates = animates }) { Size = new System.Drawing.Size(700, 480) };

        [Fact]
        public void C_s_button_is_inactive_with_its_reason_on_its_own_line_as_the_window_s_other_places()
        {
            bool can = false;
            var recognize = new PageAction("rebarx.recognize", "Recognize this workbook", null,
                new ButtonAction(() => { }, () => can, () => "The workbook is read-only, so the window only shows it."));

            using (var button = new ActionButton(recognize))
            {
                Assert.False(button.Enabled);
                Assert.Equal("The workbook is read-only, so the window only shows it.", button.AccessibleDescription);
                Assert.Equal("Recognize this workbook\nThe workbook is read-only, so the window only shows it.", button.InactiveTip);

                can = true;
                button.Read();

                Assert.True(button.Enabled);
                Assert.Null(button.AccessibleDescription);
                Assert.Null(button.InactiveTip);
            }
        }

        [Fact]
        public void C_s_button_with_no_decided_use_says_not_available_yet()
        {
            using (var button = new ActionButton(new PageAction("rebarx.later", "Later", null, null)))
            {
                Assert.False(button.Enabled);
                Assert.Equal(WindowWords.NotDecided, button.AccessibleDescription);
                Assert.Equal("Later\n" + WindowWords.NotDecided, button.InactiveTip);
            }
        }

        [Theory]
        [InlineData(0, 1.0)]
        [InlineData(1000, 0.5)]
        [InlineData(2000, 1.0)]
        [InlineData(3000, 0.5)]
        public void The_skeleton_pulses_from_full_to_half_and_back_in_two_seconds(long ms, double opacity)
        {
            Assert.Equal(opacity, Skeleton.Opacity(ms), 3);
        }

        [Fact]
        public void The_skeleton_eases_as_cubic_bezier_0_4_0_0_6_1()
        {
            // A quarter in, the first half is halfway in time; the curve is symmetric, so halfway in its change too.
            Assert.Equal(0.75, Skeleton.Opacity(500), 3);
            // Slow at the start: a tenth of the half moves less than a tenth of the way.
            Assert.True(1 - Skeleton.Opacity(100) < 0.05 * 0.5 * 2);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_skeleton_pulses_only_while_Windows_animates(bool animates)
        {
            var page = new WindowPage("rebarx.schedule", "Bar schedule") { State = PageState.Loading };

            using (PageArea area = NewPage(animates))
            {
                area.Show(page, null);

                Skeleton skeleton = Descendants(area).OfType<Skeleton>().Single();
                Assert.Equal(animates, skeleton.Pulses);
                Assert.Equal("Bar schedule", skeleton.AccessibleName);
            }
        }

        // The choice menu is edged in the window's border (Supabase DropdownMenu; #940's gate, adversary SHOULD-1), while the
        // window's own strips draw no border. Drawn to a bitmap: the menu is never shown.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_choice_menu_is_edged_in_the_window_s_border_and_the_window_s_strips_are_not(bool menu)
        {
            WindowTheme theme = Dark;
            ToolStripRenderer renderer = menu
                ? new WindowRenderer(theme, () => 96, new MenuColours(theme, theme.Page))
                : new WindowRenderer(theme, () => 96);
            using (var strip = new ContextMenuStrip { Renderer = renderer, ShowImageMargin = false })
            {
                strip.Items.Add("Pile");
                strip.Items.Add("Footing");
                strip.Size = strip.GetPreferredSize(System.Drawing.Size.Empty);
                using (var bitmap = new System.Drawing.Bitmap(strip.Width, strip.Height))
                {
                    strip.DrawToBitmap(bitmap, new System.Drawing.Rectangle(0, 0, strip.Width, strip.Height));
                    int left = bitmap.GetPixel(0, strip.Height / 2).ToArgb(), right = bitmap.GetPixel(strip.Width - 1, strip.Height / 2).ToArgb();
                    if (menu)
                    {
                        Assert.Equal(theme.Border.ToArgb(), left);
                        Assert.Equal(theme.Border.ToArgb(), right);
                    }
                    else
                    {
                        // No edge: the outermost pixels are the strip's own fill.
                        int fill = ((ToolStripProfessionalRenderer)renderer).ColorTable.ToolStripDropDownBackground.ToArgb();
                        Assert.Equal(fill, left);
                        Assert.Equal(fill, right);
                    }
                }
            }
        }

        private static System.Collections.Generic.IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }
    }
}
