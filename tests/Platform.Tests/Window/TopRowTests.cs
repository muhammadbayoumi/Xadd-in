using System;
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
    /// A1 at the start of the top row (W-S6 part 2a, #807): the menu, the sidebar toggle, back and forward, as the window's
    /// button list holds them (#267), drawn as a native <see cref="ToolStrip"/> (#181's map, row A1). Only the toggle acts
    /// in part 2: the menu's use is not decided, and back and forward wait for the window's history. No window is shown.
    /// </summary>
    public class TopRowTests
    {
        private static WindowTheme Dark => WindowTheme.From(PackRegistry.ClayDark);

        public static readonly TheoryData<int> Dpis = new TheoryData<int> { 96, 120, 144, 168, 192, 240 };

        private static ButtonPart A1(Action toggle) =>
            new ButtonPart("A1", id => id == "a1.sidebar-toggle" ? new ButtonAction(toggle) : null);

        private static TopRow Row(Action toggle = null, int dpi = 96)
        {
            var row = new TopRow(Dark, A1(toggle ?? (() => { })), new DrawnFrameTests.FakeApi());
            row.ApplyDpi(dpi);
            row.Width = 1000;
            row.PerformLayout();
            return row;
        }

        private static ToolStripItem Item(TopRow row, string id) => row.A1.Items[id];

        [Fact]
        public void A1_holds_the_menu_the_sidebar_toggle_back_and_forward_in_the_list_s_order()
        {
            using (TopRow row = Row())
            {
                Assert.Equal(
                    new[] { "a1.menu", "a1.sidebar-toggle", NavigationButtons.BackId, NavigationButtons.ForwardId },
                    row.A1.Items.Cast<ToolStripItem>().Select(i => i.Name).ToArray());
                Assert.All(row.A1.Items.Cast<ToolStripItem>(), i => Assert.IsType<ToolStripButton>(i));
            }
        }

        [Fact]
        public void Only_the_toggle_acts_and_the_others_are_drawn_inactive_with_their_reason()
        {
            using (TopRow row = Row())
            {
                Assert.True(Item(row, "a1.sidebar-toggle").Enabled);
                foreach (string id in new[] { "a1.menu", NavigationButtons.BackId, NavigationButtons.ForwardId })
                {
                    ToolStripItem item = Item(row, id);
                    Assert.False(item.Enabled);
                    Assert.True(item.Available);
                    Assert.Equal("Not available yet", item.AccessibleDescription);
                    Assert.EndsWith("\nNot available yet", item.ToolTipText);
                }
                Assert.Null(Item(row, "a1.sidebar-toggle").AccessibleDescription);
            }
        }

        [Fact]
        public void Pressing_the_toggle_runs_the_window_s_action_for_it()
        {
            int pressed = 0;
            using (TopRow row = Row(() => pressed++))
            {
                Item(row, "a1.sidebar-toggle").PerformClick();
                Assert.Equal(1, pressed);
                // An inactive button does nothing.
                Item(row, "a1.menu").PerformClick();
                Assert.Equal(1, pressed);
            }
        }

        // Fluent 2's Nav names its toggle "Collapse navigation" and "Expand navigation" (#181's map, row A1, [F-NAV]):
        // Claude's words were not measured, so Clay takes Fluent's (#306 -7800605080).
        [Fact]
        public void The_toggle_s_words_follow_the_sidebar()
        {
            using (TopRow row = Row())
            {
                ToolStripItem toggle = Item(row, "a1.sidebar-toggle");
                row.SetSidebarOpen(true);
                Assert.Equal("Collapse navigation", toggle.AccessibleName);
                Assert.Equal("Collapse navigation", toggle.ToolTipText);
                row.SetSidebarOpen(false);
                Assert.Equal("Expand navigation", toggle.AccessibleName);
                Assert.Equal("Expand navigation", toggle.ToolTipText);
            }
        }

        // Claude's top-bar icon buttons, measured 28 square and 32 apart (oxygen#5 -7483940503); Supabase's header starts
        // 16 in (LayoutHeader.tsx@86c813ec:118). Each icon is Lucide's, 16 logical pixels square.
        [Theory]
        [MemberData(nameof(Dpis))]
        public void Each_A1_button_is_28_logical_pixels_square_32_apart_from_16_in(int dpi)
        {
            using (TopRow row = Row(dpi: dpi))
            {
                ToolStripItem[] items = row.A1.Items.Cast<ToolStripItem>().ToArray();
                int size = DpiScale.ToPixels(28, dpi);
                Assert.Equal(DpiScale.ToPixels(16, dpi), items[0].Bounds.Left);
                for (int i = 0; i < items.Length; i++)
                {
                    Assert.Equal(new Size(size, size), items[i].Size);
                    Assert.Equal(new Size(DpiScale.ToPixels(LucideIcons.Size, dpi), DpiScale.ToPixels(LucideIcons.Size, dpi)),
                        items[i].Image.Size);
                    if (i > 0)
                        Assert.InRange(items[i].Bounds.Left - items[i - 1].Bounds.Left,
                            DpiScale.ToPixels(32, dpi) - 1, DpiScale.ToPixels(32, dpi) + 1);
                }
                // A1 sits in the row above its line, and its buttons are centred in it.
                Assert.Equal(0, row.A1.Top);
                Assert.Equal(row.Height - 1, row.A1.Height);
            }
        }

        [Fact]
        public void A1_s_buttons_answer_as_client_and_the_toggle_is_found_on_the_screen()
        {
            using (var form = new Form { StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 1000, 600) })
            using (TopRow row = Row())
            {
                row.Dock = DockStyle.Top;
                form.Controls.Add(row);
                IntPtr unused = form.Handle;
                form.PerformLayout();
                ToolStripItem toggle = Item(row, "a1.sidebar-toggle");
                Point centre = row.A1.PointToScreen(new Point(toggle.Bounds.Left + toggle.Width / 2, toggle.Bounds.Top + toggle.Height / 2));

                Assert.Equal(DrawnFrame.HTCLIENT, row.ZoneAt(centre));
                Assert.True(row.IsOnToggle(centre));
                Point menu = row.A1.PointToScreen(new Point(Item(row, "a1.menu").Bounds.Left + 2, toggle.Bounds.Top + 2));
                Assert.Equal(DrawnFrame.HTCLIENT, row.ZoneAt(menu));
                Assert.False(row.IsOnToggle(menu));
                Point beyond = row.PointToScreen(new Point(row.A1.Right + 40, 10));
                Assert.False(row.IsOnToggle(beyond));
            }
        }

        [Fact]
        public void A_DPI_change_draws_the_icons_again_and_frees_the_old_ones()
        {
            using (TopRow row = Row())
            {
                Image before = Item(row, "a1.sidebar-toggle").Image;
                row.ApplyDpi(192);
                Image after = Item(row, "a1.sidebar-toggle").Image;
                Assert.NotSame(before, after);
                Assert.Equal(32, after.Width);
                Assert.Throws<ArgumentException>(() => before.Width.ToString());
            }
        }

        [Fact]
        public void The_row_refuses_what_it_cannot_draw()
        {
            var api = new DrawnFrameTests.FakeApi();
            Assert.Throws<ArgumentNullException>(() => new TopRow(null, A1(() => { }), api));
            Assert.Throws<ArgumentNullException>(() => new TopRow(Dark, null, api));
            Assert.Throws<ArgumentNullException>(() => new TopRow(Dark, A1(() => { }), null));
            Assert.Throws<ArgumentException>(() => new TopRow(Dark, new ButtonPart("A2", id => null), api));
        }

        // An inactive button's icon is drawn in IconDisabled, the acting one's in IconForeground: the icon's most covered
        // pixels take its colour, nearer it than the other role, within GDI+'s anti-aliasing (#824's gate, tests SHOULD-3).
        [Theory]
        [MemberData(nameof(Dpis))]
        public void An_inactive_button_s_icon_takes_the_disabled_colour_and_the_toggle_s_the_rest_colour(int dpi)
        {
            using (TopRow row = Row(dpi: dpi))
            {
                AssertIconIn((Bitmap)Item(row, "a1.menu").Image, Dark.IconDisabled, Dark.IconForeground);
                AssertIconIn((Bitmap)Item(row, NavigationButtons.BackId).Image, Dark.IconDisabled, Dark.IconForeground);
                AssertIconIn((Bitmap)Item(row, "a1.sidebar-toggle").Image, Dark.IconForeground, Dark.IconDisabled);
            }
        }

        private static void AssertIconIn(Bitmap icon, Color expected, Color other)
        {
            int most = 0;
            for (int y = 0; y < icon.Height; y++)
                for (int x = 0; x < icon.Width; x++)
                    most = Math.Max(most, icon.GetPixel(x, y).A);
            Assert.True(most > 0, "The icon is empty.");
            for (int y = 0; y < icon.Height; y++)
                for (int x = 0; x < icon.Width; x++)
                {
                    Color c = icon.GetPixel(x, y);
                    if (c.A != most) continue;
                    Assert.True(Distance(c, expected) <= 3, "A pixel of " + c + " is not " + expected + ".");
                    Assert.True(Distance(c, expected) < Distance(c, other));
                }
        }

        private static int Distance(Color a, Color b) =>
            Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));
    }
}
