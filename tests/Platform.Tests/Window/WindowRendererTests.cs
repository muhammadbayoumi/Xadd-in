using System;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.window;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The strips' renderer (W-S6 part 2a, ported from part 1's mock 1bbc653), driven through ToolStripRenderer's own
    /// Draw calls on items that stand alone, so no window is shown (#824's gate, tests SHOULD-4).
    /// </summary>
    public class WindowRendererTests
    {
        private static WindowTheme Dark => WindowTheme.From(PackRegistry.ClayDark);

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void An_item_s_words_take_the_foreground_and_over_a_hover_the_hover_foreground(bool contrast)
        {
            WindowTheme theme = contrast ? WindowTheme.Contrast() : Dark;
            var renderer = new WindowRenderer(theme, () => 96);
            using (var strip = new ToolStrip())
            using (var bitmap = new Bitmap(100, 30))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                var item = new ToolStripButton("Words");
                strip.Items.Add(item);
                var rest = new ToolStripItemTextRenderEventArgs(g, item, "Words", new Rectangle(0, 0, 100, 30), Color.Red, strip.Font, TextFormatFlags.Default);
                renderer.DrawItemText(rest);
                Assert.Equal(theme.Foreground, rest.TextColor);

                item.Select();
                Assert.True(item.Selected);
                var hover = new ToolStripItemTextRenderEventArgs(g, item, "Words", new Rectangle(0, 0, 100, 30), Color.Red, strip.Font, TextFormatFlags.Default);
                renderer.DrawItemText(hover);
                Assert.Equal(theme.HoverForeground, hover.TextColor);
            }
        }

        // The renderer takes its DPI only from its owner, never from DeviceDpi, so it refuses to be made without one
        // (#824's round-1 re-review, tests SHOULD-2).
        [Fact]
        public void A_renderer_is_never_made_without_its_theme_or_its_owner_s_DPI()
        {
            Assert.Equal("dpi", Assert.Throws<ArgumentNullException>(() => new WindowRenderer(Dark, null)).ParamName);
            Assert.Equal("theme", Assert.Throws<ArgumentNullException>(() => new WindowRenderer(null, () => 96)).ParamName);
        }

        // WinForms would draw a disabled item's words in SystemColors.GrayText; the renderer draws the pack's inactive
        // colour (#691).
        [Fact]
        public void A_disabled_item_s_words_are_drawn_in_the_inactive_colour()
        {
            WindowTheme theme = Dark;
            var renderer = new WindowRenderer(theme, () => 96);
            using (var strip = new ToolStrip())
            using (var font = new Font("Segoe UI", 28f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bitmap = new Bitmap(120, 48))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(theme.Background);
                var item = new ToolStripButton("IIII") { Enabled = false };
                strip.Items.Add(item);
                renderer.DrawItemText(new ToolStripItemTextRenderEventArgs(g, item, "IIII", new Rectangle(0, 0, 120, 48), Color.Red, font, TextFormatFlags.Default));
                Assert.True(Has(bitmap, theme.InactiveForeground), "No pixel of the words is in the inactive colour.");
                Assert.False(Has(bitmap, SystemColors.GrayText) && SystemColors.GrayText.ToArgb() != theme.InactiveForeground.ToArgb());
            }
        }

        // G1's Delete (#961, #968): while it can act, its words are the pack's destructive colour at rest and, over the
        // hover, the lighter red that keeps them at 4.5:1; inactive, the pack's inactive colour, like every other item
        // (#1020's gate, tests SHOULD-1).
        [Theory]
        [MemberData(nameof(WindowMenusTests.Packs), MemberType = typeof(WindowMenusTests))]
        public void A_destructive_menu_item_s_words_are_red_at_rest_and_the_lighter_red_over_the_hover(string pack)
        {
            WindowTheme theme = WindowMenusTests.Theme(pack);
            var renderer = new WindowRenderer(theme, () => 96);
            using (var menu = new ContextMenuStrip())
            using (var font = new Font("Segoe UI", 28f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bitmap = new Bitmap(120, 48))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                var item = new ToolStripMenuItem("IIII") { Tag = WindowRenderer.Destructive };
                menu.Items.Add(item);
                var rest = new ToolStripItemTextRenderEventArgs(g, item, "IIII", new Rectangle(0, 0, 120, 48), Color.Red, font, TextFormatFlags.Default);
                renderer.DrawItemText(rest);
                Assert.Equal(theme.Page.StopText, rest.TextColor);

                item.Select();
                Assert.True(item.Selected);
                var hover = new ToolStripItemTextRenderEventArgs(g, item, "IIII", new Rectangle(0, 0, 120, 48), Color.Red, font, TextFormatFlags.Default);
                renderer.DrawItemText(hover);
                Assert.Equal(theme.Page.StopTextHover, hover.TextColor);
                // Clay dark is the one pack whose red changes over the hover: only there does the assert above tell the
                // hover's colour from the colour at rest.
                if (pack == "clay.dark")
                    Assert.NotEqual(theme.Page.StopText, theme.Page.StopTextHover);

                g.Clear(theme.Page.Popover);
                item.Enabled = false;
                renderer.DrawItemText(new ToolStripItemTextRenderEventArgs(g, item, "IIII", new Rectangle(0, 0, 120, 48), Color.Red, font, TextFormatFlags.Default));
                Assert.True(Has(bitmap, theme.InactiveForeground), "No pixel of the inactive Delete is in the inactive colour.");
                if (theme.Page.StopText.ToArgb() != theme.InactiveForeground.ToArgb())
                    Assert.False(Has(bitmap, theme.Page.StopText), "The inactive Delete is drawn in the destructive colour.");
            }
        }

        // A menu's line that is not a command (G4.1, who is signed in) is muted; a label in a strip is not (#1020's gate,
        // tests SHOULD-4).
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_menu_s_line_is_muted_and_a_strip_s_label_is_not(bool contrast)
        {
            WindowTheme theme = contrast ? WindowTheme.Contrast() : Dark;
            var renderer = new WindowRenderer(theme, () => 96);
            using (var menu = new ContextMenuStrip())
            using (var strip = new ToolStrip())
            using (var bitmap = new Bitmap(100, 30))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                var line = new ToolStripLabel("Muhammad");
                menu.Items.Add(line);
                var inMenu = new ToolStripItemTextRenderEventArgs(g, line, "Muhammad", new Rectangle(0, 0, 100, 30), Color.Red, menu.Font, TextFormatFlags.Default);
                renderer.DrawItemText(inMenu);
                Assert.Equal(theme.MutedForeground, inMenu.TextColor);

                var label = new ToolStripLabel("Title");
                strip.Items.Add(label);
                var inStrip = new ToolStripItemTextRenderEventArgs(g, label, "Title", new Rectangle(0, 0, 100, 30), Color.Red, strip.Font, TextFormatFlags.Default);
                renderer.DrawItemText(inStrip);
                Assert.Equal(theme.Foreground, inStrip.TextColor);
            }
        }

        [Fact]
        public void An_icon_is_drawn_as_it_is_at_rest_and_in_IconHover_under_the_pointer()
        {
            WindowTheme theme = Dark;
            var renderer = new WindowRenderer(theme, () => 96);
            using (var strip = new ToolStrip())
            using (var icon = new Bitmap(16, 16))
            using (var bitmap = new Bitmap(16, 16))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                using (Graphics ig = Graphics.FromImage(icon)) ig.Clear(Color.Red);
                var item = new ToolStripButton { Image = icon };
                strip.Items.Add(item);
                renderer.DrawItemImage(new ToolStripItemImageRenderEventArgs(g, item, new Rectangle(0, 0, 16, 16)));
                Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(8, 8).ToArgb());

                item.Select();
                renderer.DrawItemImage(new ToolStripItemImageRenderEventArgs(g, item, new Rectangle(0, 0, 16, 16)));
                Assert.Equal(theme.IconHover.ToArgb(), bitmap.GetPixel(8, 8).ToArgb());
            }
        }

        // A2.3's export split (#1191): an outline in the border role with a line before its chevron; a hover fill under the
        // main part only while its command can act; and, while it cannot, its words in the inactive colour though the
        // button stays enabled for its chevron. Drawn through the renderer's own calls on a strip never shown.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_export_split_draws_its_outline_divider_and_a_hover_only_on_a_main_part_that_acts(bool mainActive)
        {
            WindowTheme theme = Dark;
            var renderer = new WindowRenderer(theme, () => 96);
            using (var strip = new ToolStrip { AutoSize = false, Size = new Size(200, 40), Renderer = renderer })
            using (var bitmap = new Bitmap(120, 28))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                var split = new ExportSplit { AutoSize = false, Size = new Size(120, 28), DropDownButtonWidth = 28, MainActive = mainActive, Text = "Export" };
                strip.Items.Add(split);
                strip.PerformLayout();
                Rectangle chevron = split.DropDownButtonBounds;
                Assert.True(chevron.Width > 0 && chevron.Left > 0, "no chevron part: " + chevron);

                g.Clear(theme.Background);
                renderer.DrawSplitButton(new ToolStripItemRenderEventArgs(g, split));
                Assert.Equal(theme.Border.ToArgb(), bitmap.GetPixel(0, 14).ToArgb());
                Assert.Equal(theme.Border.ToArgb(), bitmap.GetPixel(119, 14).ToArgb());
                Assert.Equal(theme.Border.ToArgb(), bitmap.GetPixel(chevron.Left, 3).ToArgb());
                Assert.Equal(theme.Background.ToArgb(), bitmap.GetPixel(10, 3).ToArgb());

                // The pointer over the main part: the main part takes the hover only while it acts; the chevron takes none.
                split.Select();
                split.PointAt(new Point(10, 14));
                Assert.False(split.PointerOnChevron);
                g.Clear(theme.Background);
                renderer.DrawSplitButton(new ToolStripItemRenderEventArgs(g, split));
                Assert.Equal((mainActive ? theme.Hover : theme.Background).ToArgb(), bitmap.GetPixel(10, 3).ToArgb());
                Assert.Equal(theme.Background.ToArgb(), bitmap.GetPixel(chevron.Left + 3, 3).ToArgb());

                // The pointer over the chevron: the chevron takes the hover, the main part none, whether or not it acts.
                split.PointAt(new Point(chevron.Left + 5, 14));
                Assert.True(split.PointerOnChevron);
                g.Clear(theme.Background);
                renderer.DrawSplitButton(new ToolStripItemRenderEventArgs(g, split));
                Assert.Equal(theme.Hover.ToArgb(), bitmap.GetPixel(chevron.Left + 3, 3).ToArgb());
                Assert.Equal(theme.Background.ToArgb(), bitmap.GetPixel(10, 3).ToArgb());

                // Windows' own mouse events move the pointer between parts, and its leaving puts it off the chevron.
                Mouse(split, "OnMouseLeave", EventArgs.Empty);
                Assert.False(split.PointerOnChevron);
                Mouse(split, "OnMouseMove", new MouseEventArgs(MouseButtons.None, 0, chevron.Left + 5, 14, 0));
                Assert.True(split.PointerOnChevron);
                Mouse(split, "OnMouseMove", new MouseEventArgs(MouseButtons.None, 0, 10, 14, 0));
                Assert.False(split.PointerOnChevron);
            }
        }

        // Which part takes a fill: the chevron's whenever the pointer or a press is on it, the main part's only while its
        // command can act, none while the button is disabled; the press's fill for a pressed part.
        [Theory]
        [InlineData(true, true, true, false, false, false, "Main")]
        [InlineData(true, true, true, true, false, false, "MainPressed")]
        [InlineData(true, false, true, false, false, false, "None")]
        [InlineData(true, false, true, true, false, false, "None")]
        [InlineData(true, true, false, false, false, false, "None")]
        [InlineData(true, false, false, false, true, false, "Chevron")]
        [InlineData(true, true, true, false, true, false, "Chevron")]
        [InlineData(true, true, false, false, true, true, "ChevronPressed")]
        [InlineData(false, true, true, true, true, true, "None")]
        public void A_split_fills_the_part_under_the_pointer_and_the_main_part_only_while_it_acts(
            bool enabled, bool mainActive, bool mainSelected, bool mainPressed, bool chevronSelected, bool chevronPressed, string expected)
        {
            Assert.Equal(expected, WindowRenderer.SplitFill(enabled, mainActive, mainSelected, mainPressed, chevronSelected, chevronPressed).ToString());
        }

        // The chevron in the inactive icon colour while the button is disabled, else the rest colour: in Clay dark the rest
        // colour stands farther from the background, so the enabled chevron's ink is the farther of the two.
        [Fact]
        public void The_split_s_chevron_takes_the_inactive_icon_colour_while_the_button_is_disabled()
        {
            WindowTheme theme = Dark;
            Assert.True(Distance(theme.IconForeground, theme.Background) > Distance(theme.IconDisabled, theme.Background));
            Assert.True(Distance(ChevronInk(true), theme.Background) > Distance(ChevronInk(false), theme.Background));
        }

        private static Color ChevronInk(bool enabled)
        {
            WindowTheme theme = Dark;
            var renderer = new WindowRenderer(theme, () => 96);
            using (var strip = new ToolStrip { AutoSize = false, Size = new Size(200, 40), Renderer = renderer })
            using (var bitmap = new Bitmap(120, 28))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                var split = new ExportSplit { AutoSize = false, Size = new Size(120, 28), DropDownButtonWidth = 28, Enabled = enabled, Text = "Export" };
                strip.Items.Add(split);
                strip.PerformLayout();
                g.Clear(theme.Background);
                renderer.DrawSplitButton(new ToolStripItemRenderEventArgs(g, split));
                Rectangle chevron = split.DropDownButtonBounds;
                chevron.Inflate(-2, -2);
                // The stroke is anti-aliased: its pixel farthest from the background stands for its colour.
                return Farthest(bitmap, chevron, theme.Background);
            }
        }

        // Raises an item's own mouse event, as its strip does for a pointer over it (the item's protected handler).
        private static void Mouse(ToolStripItem item, string handler, EventArgs e) =>
            item.GetType().GetMethod(handler, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance,
                null, new[] { e.GetType() }, null).Invoke(item, new object[] { e });

        private static Color Farthest(Bitmap bitmap, Rectangle area, Color from)
        {
            Color best = from;
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++)
                    if (Distance(bitmap.GetPixel(x, y), from) > Distance(best, from)) best = bitmap.GetPixel(x, y);
            return best;
        }

        private static int Distance(Color a, Color b) =>
            Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);

        [Fact]
        public void An_export_split_whose_main_command_cannot_act_draws_its_words_inactive_while_enabled()
        {
            WindowTheme theme = Dark;
            var renderer = new WindowRenderer(theme, () => 96);
            using (var strip = new ToolStrip())
            using (var font = new Font("Segoe UI", 28f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bitmap = new Bitmap(120, 48))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                var split = new ExportSplit { Text = "IIII", MainActive = false };
                strip.Items.Add(split);
                Assert.True(split.Enabled);
                g.Clear(theme.Background);
                var args = new ToolStripItemTextRenderEventArgs(g, split, "IIII", new Rectangle(0, 0, 120, 48), Color.Red, font, TextFormatFlags.Default);
                renderer.DrawItemText(args);
                Assert.True(Has(bitmap, theme.InactiveForeground), "No pixel of the words is in the inactive colour.");

                split.MainActive = true;
                g.Clear(theme.Background);
                renderer.DrawItemText(new ToolStripItemTextRenderEventArgs(g, split, "IIII", new Rectangle(0, 0, 120, 48), Color.Red, font, TextFormatFlags.Default));
                Assert.False(Has(bitmap, theme.InactiveForeground) && theme.InactiveForeground.ToArgb() != theme.Foreground.ToArgb());
            }
        }

        private static bool Has(Bitmap bitmap, Color colour)
        {
            for (int y = 0; y < bitmap.Height; y++)
                for (int x = 0; x < bitmap.Width; x++)
                    if (bitmap.GetPixel(x, y).ToArgb() == colour.ToArgb()) return true;
            return false;
        }
    }
}
