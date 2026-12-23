using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Platform.Tests.Drawing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// E2, the open page's status items in the status line (#1128): where they sit, what draws them, what a press does,
    /// their tones, and that the view shows the open page's. The line is never shown: its renderer is driven through
    /// ToolStripRenderer's own Draw calls, on pictures of its own items. The view's window is never shown either; a handle
    /// is made only where the view needs it.
    /// </summary>
    public class StatusItemsTests
    {
        private static WindowTheme Light => WindowTheme.From(PackRegistry.ClayLight);
        private static WindowTheme Dark => WindowTheme.From(PackRegistry.ClayDark);

        // Each tone and the icon the line draws it with (#1128's table); Neutral has none.
        private static readonly Dictionary<StatusTone, string> Icons = new Dictionary<StatusTone, string>
        {
            { StatusTone.Info, "info" },
            { StatusTone.Warning, "triangle-alert" },
            { StatusTone.Error, "circle-x" },
            { StatusTone.Success, "circle-check" },
        };

        private const string Tab = "rebarx.issues";

        [Fact]
        public void Items_come_after_E1_in_their_order()
        {
            using (var line = Line(Dark, Item("rebarx.source", "Piles"), Item("rebarx.calculate", "Calculate")))
            {
                line.ShowLine(new LineMessage(LineState.Running, "Calculating"));
                Assert.Equal(3, line.Items.Count);
                Assert.Equal("Calculating", line.Items[0].Text);
                Assert.Equal("rebarx.source", line.Items[1].Name);
                Assert.Equal("rebarx.calculate", line.Items[2].Name);
                Assert.Equal("Piles", line.Items[1].Text);
                Assert.Equal("Calculate", line.Items[2].Text);

                // E1 keeps its spring: it takes the room before the items, which sit at the line's end, in their order.
                line.Width = 1000;
                line.PerformLayout();
                ToolStripItem e1 = line.Items[0], first = line.Items[1], second = line.Items[2];
                string bounds = string.Join(" | ", line.Items.Cast<ToolStripItem>().Select(i => "'" + i.Name + "' " + i.Bounds));
                Assert.True(e1.Bounds.Width > line.ClientSize.Width / 2, "E1 takes the room before the items: " + bounds);
                Assert.True(e1.Bounds.Right <= first.Bounds.Left, "E1, then the first item: " + bounds);
                Assert.True(first.Bounds.Right <= second.Bounds.Left, "the first item, then the second: " + bounds);
                // The last ends where the line's own right padding begins.
                Assert.True(second.Bounds.Right <= line.ClientSize.Width, "the items end inside the line: " + bounds);
                Assert.True(second.Bounds.Right >= line.ClientSize.Width - line.Padding.Right, "the items sit at the line's end: " + bounds);
                foreach (ToolStripItem part in new[] { first, second })
                    Assert.True(part.Bounds.Top >= 0 && part.Bounds.Bottom <= line.ClientSize.Height, part.Name + " lies inside the line: " + bounds);
            }
        }

        [Fact]
        public void An_item_that_only_shows_is_a_label()
        {
            StatusItem source = Item("rebarx.source", "Piles");
            StatusItem count = Item("rebarx.issue-count", "3 issues", opensTab: Tab);
            StatusItem inputs = Item("rebarx.inputs", "Piles", opensPage: "rebarx.piles.inputs");
            using (var line = Line(Dark, source, count, inputs, Item("rebarx.calculate", "Calculate", action: new ButtonAction(() => { }))))
            {
                ToolStripItem shows = Assert.IsType<ToolStripStatusLabel>(line.Items["rebarx.source"]);
                // It only shows: read as text, as E1 is, and always as it is.
                Assert.Equal(AccessibleRole.StaticText, shows.AccessibleRole);
                Assert.True(shows.Enabled);
                Assert.Equal("Piles", shows.Text);
                Assert.Equal("Piles", shows.AccessibleName);
                Assert.Equal(Dark.MutedForeground, shows.ForeColor);
                Assert.IsType<ToolStripButton>(line.Items["rebarx.issue-count"]);
                Assert.IsType<ToolStripButton>(line.Items["rebarx.inputs"]);
                Assert.IsType<ToolStripButton>(line.Items["rebarx.calculate"]);
                // Each keeps the status item it shows.
                Assert.Same(source, shows.Tag);
                Assert.Same(count, line.Items["rebarx.issue-count"].Tag);
                Assert.Same(inputs, line.Items["rebarx.inputs"].Tag);
            }
        }

        [Fact]
        public void Pressing_an_action_item_runs_it_once()
        {
            int runs = 0;
            using (var line = Line(Dark, Item("rebarx.calculate", "Calculate", action: new ButtonAction(() => runs++))))
            {
                var button = Assert.IsType<ToolStripButton>(line.Items["rebarx.calculate"]);
                button.PerformClick();
                Assert.Equal(1, runs);
                // The press reads the item again where it is: the strip item is kept.
                Assert.Same(button, line.Items["rebarx.calculate"]);
            }
        }

        [Fact]
        public void Pressing_reads_the_items_again()
        {
            StatusItem item = null;
            item = Item("rebarx.calculate", "Calculate", action: new ButtonAction(() => { item.Text = "Written"; item.Tone = StatusTone.Info; }));
            using (var line = Line(Dark, item))
            {
                var button = Assert.IsType<ToolStripButton>(line.Items["rebarx.calculate"]);
                Assert.Null(button.Image);
                button.PerformClick();
                Assert.Equal("Written", button.Text);
                Assert.Equal("Written", button.AccessibleName);
                Assert.NotNull(button.Image);
                Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, button.DisplayStyle);
                Assert.Equal(Rgb(Dark.Page.Info), Rgb(Ink(button.Image)));
            }
        }

        [Fact]
        public void An_item_whose_action_cannot_run_is_inactive_with_its_reason()
        {
            int runs = 0;
            using (var line = Line(Dark, Item("rebarx.calculate", "Calculate", StatusTone.Warning,
                action: new ButtonAction(() => runs++, () => false, () => "Open a workbook first"))))
            {
                var button = Assert.IsType<ToolStripButton>(line.Items["rebarx.calculate"]);
                Assert.False(button.Enabled);
                Assert.Contains("Open a workbook first", button.ToolTipText);
                Assert.Equal("Open a workbook first", button.AccessibleDescription);
                button.PerformClick();
                Assert.Equal(0, runs);
                // Inactive, its icon is the theme's inactive one.
                Assert.Equal(Rgb(Dark.IconDisabled), Rgb(Ink(button.Image)));
            }
        }

        [Fact]
        public void A_tab_or_page_item_calls_open_with_itself()
        {
            var opened = new List<StatusItem>();
            StatusItem tab = Item("rebarx.issue-count", "3 issues", StatusTone.Warning, opensTab: Tab);
            StatusItem page = Item("rebarx.inputs", "Piles", opensPage: "rebarx.piles.inputs");
            using (var line = new StatusLine(Dark))
            {
                line.ShowItems(new[] { tab, page }, opened.Add);
                Assert.IsType<ToolStripButton>(line.Items["rebarx.issue-count"]);
                Assert.IsType<ToolStripButton>(line.Items["rebarx.inputs"]);
                line.Items["rebarx.issue-count"].PerformClick();
                line.Items["rebarx.inputs"].PerformClick();
                Assert.Equal(new[] { tab, page }, opened);
            }
        }

        [Theory]
        [MemberData(nameof(WindowMenusTests.Packs), MemberType = typeof(WindowMenusTests))]
        public void Neutral_has_no_icon_and_each_other_tone_its_own(string pack)
        {
            WindowTheme theme = WindowMenusTests.Theme(pack);
            StatusItem[] toned =
            {
                Item("rebarx.calculated", "Calculated", StatusTone.Info),
                Item("rebarx.issue-count", "3 issues", StatusTone.Warning),
                Item("rebarx.failed", "Failed", StatusTone.Error),
                Item("rebarx.none", "No errors or warnings", StatusTone.Success),
            };
            using (var line = Line(theme, new[] { Item("rebarx.source", "Piles") }.Concat(toned).ToArray()))
            {
                ToolStripItem neutral = line.Items["rebarx.source"];
                Assert.Null(neutral.Image);
                Assert.Equal(ToolStripItemDisplayStyle.Text, neutral.DisplayStyle);
                foreach (StatusItem item in toned)
                {
                    ToolStripItem part = line.Items[item.Id];
                    Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, part.DisplayStyle);
                    Assert.True(Rgb(Tone(theme, item.Tone)) == Rgb(Ink(part.Image)), pack + ": " + item.Tone + "'s colour is " + Ink(part.Image));
                    // Its own icon, as LucideIcons draws it in that colour.
                    using (Bitmap expected = LucideIcons.Draw(Icons[item.Tone], Tone(theme, item.Tone), 96))
                        Assert.True(SamePicture(expected, (Bitmap)part.Image), pack + ": " + item.Tone + " is not Lucide's " + Icons[item.Tone]);
                }
            }
        }

        // The words stay muted for every tone, so the tone is an icon: one needs 3:1 where words need 4.5:1 (WCAG 1.4.11
        // and 1.4.3), which is why the tone is not coloured words.
        [Theory]
        [MemberData(nameof(WindowMenusTests.Packs), MemberType = typeof(WindowMenusTests))]
        public void Each_tone_icon_clears_three_to_one_on_the_line(string pack)
        {
            WindowTheme theme = WindowMenusTests.Theme(pack);
            StatusItem[] items = Icons.Keys.Select(tone => Item(ToneId(tone), tone.ToString(), tone)).ToArray();
            using (var line = Line(theme, items))
            {
                foreach (StatusItem item in items)
                {
                    double ratio = DrawingPalettesTests.Ratio(Ink(line.Items[item.Id].Image), theme.Background);
                    Assert.True(ratio >= 3.0, pack + ": " + item.Tone + "'s icon reads " + ratio.ToString("0.00") + ":1 on the line.");
                }
            }
        }

        // The owner chose Claude's green for every good result the window marks (#1683, Oxygen decision 0038): each pack's own
        // success, and Windows' words colour in a contrast theme, which has no green.
        [Theory]
        [MemberData(nameof(WindowMenusTests.Packs), MemberType = typeof(WindowMenusTests))]
        public void Success_is_the_pack_s_green_and_Windows_words_in_a_contrast_theme(string pack)
        {
            Pack colours = WindowMenusTests.PackOf(pack);
            Color expected = colours == null ? SystemColors.WindowText : new WinFormsColors(colours.Colors).Success;
            using (var line = Line(WindowMenusTests.Theme(pack), Item("rebarx.none", "No errors or warnings", StatusTone.Success)))
                Assert.Equal(Rgb(expected), Rgb(Ink(line.Items["rebarx.none"].Image)));
        }

        [Fact]
        public void Showing_again_replaces_the_items_and_frees_their_images()
        {
            using (var line = Line(Dark, Item("rebarx.calculated", "Written", StatusTone.Info), Item("rebarx.issue-count", "3 issues", StatusTone.Warning)))
            {
                Image first = line.Items[1].Image, second = line.Items[2].Image;
                ToolStripItem old = line.Items[1];
                line.ShowItems(new[] { Item("rebarx.source", "Piles") }, Nothing);
                Assert.Equal(2, line.Items.Count);
                Assert.Equal("rebarx.source", line.Items[1].Name);
                Assert.NotSame(old, line.Items[1]);
                Assert.Throws<ArgumentException>(() => first.Width);
                Assert.Throws<ArgumentException>(() => second.Width);
            }
        }

        [Fact]
        public void Disposing_the_line_frees_the_images_its_items_hold()
        {
            var line = Line(Dark, Item("rebarx.issue-count", "3 issues", StatusTone.Warning), Item("rebarx.calculate", "Calculate"));
            Image icon = line.Items[1].Image;
            line.Dispose();
            Assert.Throws<ArgumentException>(() => icon.Width);
        }

        [Fact]
        public void A_new_theme_draws_the_icons_again()
        {
            using (var line = Line(Light, Item("rebarx.issue-count", "3 issues", StatusTone.Warning)))
            {
                ToolStripItem item = line.Items[1];
                Assert.Equal(Rgb(Light.Page.WarningText), Rgb(Ink(item.Image)));
                Image before = item.Image;
                line.ApplyTheme(Dark);
                Assert.Equal(Rgb(Dark.Page.WarningText), Rgb(Ink(item.Image)));
                Assert.NotSame(before, item.Image);
                Assert.Throws<ArgumentException>(() => before.Width);
                Assert.Equal(Dark.MutedForeground, item.ForeColor);
            }
        }

        [Fact]
        public void A_new_DPI_draws_the_icons_again_at_the_new_size()
        {
            using (var line = Line(Dark, Item("rebarx.issue-count", "3 issues", StatusTone.Warning)))
            {
                ToolStripItem item = line.Items[1];
                Assert.Equal(new Size(16, 16), item.Image.Size);
                line.ApplyDpi(144);
                Assert.Equal(new Size(24, 24), item.Image.Size);
                Assert.Equal(Rgb(Dark.Page.WarningText), Rgb(Ink(item.Image)));
            }
        }

        [Fact]
        public void The_line_is_a_tab_stop_only_with_a_button()
        {
            using (var line = new StatusLine(Dark))
            {
                Assert.False(line.TabStop);
                line.ShowItems(new[] { Item("rebarx.source", "Piles"), Item("rebarx.written", "Written", StatusTone.Info) }, Nothing);
                Assert.False(line.TabStop);
                line.ShowItems(new[] { Item("rebarx.calculate", "Calculate", action: new ButtonAction(() => { })) }, Nothing);
                Assert.True(line.TabStop);
                line.ShowItems(null, Nothing);
                Assert.Single(line.Items);
                Assert.False(line.TabStop);
            }
        }

        [Fact]
        public void Null_items_show_none_and_null_open_throws()
        {
            using (var line = Line(Dark, Item("rebarx.source", "Piles")))
            {
                line.ShowItems(null, Nothing);
                Assert.Single(line.Items);
                line.ShowItems(new[] { Item("rebarx.source", "Piles") }, Nothing);
                Assert.Equal(2, line.Items.Count);
                // A refused call leaves the line as it was.
                Assert.Equal("open", Assert.Throws<ArgumentNullException>(() => line.ShowItems(null, null)).ParamName);
                Assert.Equal("open", Assert.Throws<ArgumentNullException>(() => line.ShowItems(new[] { Item("rebarx.other", "Other") }, null)).ParamName);
                Assert.Equal(2, line.Items.Count);
                Assert.Equal("rebarx.source", line.Items[1].Name);
            }
        }

        // #1128: a button draws nothing at rest, the theme's hover while it is under the pointer.
        [Theory]
        [MemberData(nameof(WindowMenusTests.Packs), MemberType = typeof(WindowMenusTests))]
        public void A_button_draws_nothing_at_rest_and_the_hover_under_the_pointer(string pack)
        {
            WindowTheme theme = WindowMenusTests.Theme(pack);
            using (var line = Line(theme, Item("rebarx.issue-count", "3 issues", opensTab: Tab)))
            {
                ToolStripRenderer renderer = line.Renderer;
                var button = (ToolStripButton)line.Items[1];
                line.PerformLayout();
                Assert.True(button.Width > 0 && button.Height > 0, "the button is laid out: " + button.Bounds);
                using (var fill = new Bitmap(button.Width, button.Height))
                using (Graphics g = Graphics.FromImage(fill))
                {
                    g.Clear(theme.Background);
                    renderer.DrawButtonBackground(new ToolStripItemRenderEventArgs(g, button));
                    Assert.True(AllAre(fill, theme.Background), pack + ": nothing at rest");

                    button.Select();
                    Assert.True(button.Selected);
                    g.Clear(theme.Background);
                    renderer.DrawButtonBackground(new ToolStripItemRenderEventArgs(g, button));
                    Assert.True(AllAre(fill, theme.Hover), pack + ": the hover while selected");
                }
            }
        }

        // A pressed button fills with the theme's pressed colour, not the hover's (#1128). The press is the strip's own
        // mouse-down route, as Windows starts one. No pack tells Pressed from Hover (WindowTheme gives both the accent over
        // the background, the owner's answer to question 13, #306 -7796198447; a contrast theme gives both Highlight), so
        // the line's theme here has another Pressed: only so does reading Hover for Pressed show.
        [Fact]
        public void A_pressed_button_fills_with_the_pressed_colour()
        {
            WindowTheme theme = WindowTheme.From(PackRegistry.ClayDark);
            Color pressed = Color.FromArgb(0x7B, 0x1F, 0xA8);
            typeof(WindowTheme).GetField("<Pressed>k__BackingField", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(theme, pressed);
            Assert.NotEqual(theme.Hover, theme.Pressed);
            Assert.NotEqual(theme.Background, theme.Pressed);
            using (var line = Line(theme, Item("rebarx.issue-count", "3 issues", opensTab: Tab)))
            {
                ToolStripRenderer renderer = line.Renderer;
                var button = (ToolStripButton)line.Items[1];
                line.PerformLayout();
                Assert.True(button.Width > 0 && button.Height > 0, "the button is laid out: " + button.Bounds);
                using (var fill = new Bitmap(button.Width, button.Height))
                using (Graphics g = Graphics.FromImage(fill))
                {
                    Press(line, button);
                    Assert.True(button.Pressed, "the strip's mouse-down route presses the button");
                    g.Clear(theme.Background);
                    renderer.DrawButtonBackground(new ToolStripItemRenderEventArgs(g, button));
                    Assert.True(AllAre(fill, pressed), "the pressed colour fills a pressed button: " + Ink(fill, theme.Background));
                }
            }
        }

        // The ring is the window's (WindowRenderer.DrawFocus): 2 DIP in the pack's ring colour round the selected button while
        // the line holds the keyboard focus, and none under the pointer alone. At 144 it is 3 pixels, which tells the line's
        // DPI from 96, read in place of it, and 2 DIP from 1. The focus is Windows' own on the line's handle, which is never
        // shown: WinForms' Focus() refuses a control that is not shown.
        [Fact]
        public void The_focus_ring_is_two_logical_pixels_in_the_focus_colour_only_under_the_keyboard()
        {
            WindowTheme theme = Dark;
            Assert.NotEqual(theme.Hover, theme.Focus);
            using (var line = Line(theme, Item("rebarx.issue-count", "3 issues", opensTab: Tab)))
            {
                line.ApplyDpi(144);
                ToolStripRenderer renderer = line.Renderer;
                var button = (ToolStripButton)line.Items[1];
                IntPtr unused = line.Handle;
                line.PerformLayout();
                button.Select();
                Assert.True(button.Selected);
                Assert.False(line.Focused);
                Assert.True(button.Width > 0 && button.Height > 0, "the button is laid out: " + button.Bounds);
                int ring = mbi.platform.hosting.DpiScale.ToPixels(2, 144);
                Assert.Equal(3, ring);
                using (var fill = new Bitmap(button.Width, button.Height))
                using (Graphics g = Graphics.FromImage(fill))
                {
                    // Under the pointer alone the line holds no focus: the hover to its edge, and no ring.
                    g.Clear(theme.Background);
                    renderer.DrawButtonBackground(new ToolStripItemRenderEventArgs(g, button));
                    Assert.True(AllAre(fill, theme.Hover), "the hover under the pointer, and no ring");

                    IntPtr before = SetFocus(line.Handle);
                    try
                    {
                        Assert.True(line.Focused, "the line holds the focus");
                        Assert.True(button.Selected);
                        Assert.Equal(new Size(fill.Width, fill.Height), button.Size);
                        g.Clear(theme.Background);
                        renderer.DrawButtonBackground(new ToolStripItemRenderEventArgs(g, button));
                        Assert.True(EdgeIs(fill, ring, theme.Focus), "a " + ring + "-pixel ring in the focus colour");
                        // No wider: inside it is the hover, which is not the ring's colour.
                        Assert.True(AllAre(fill, new Rectangle(ring, ring, fill.Width - 2 * ring, fill.Height - 2 * ring), theme.Hover),
                            "inside the ring, the hover: it is wider than " + ring + " pixels");
                    }
                    finally { SetFocus(before); }
                }
            }
        }

        // A press on an item, as the strip's own mouse-down route starts one: the item is pressed from then, until the mouse
        // leaves it.
        private static void Press(ToolStrip strip, ToolStripItem item)
        {
            var at = new MouseEventArgs(MouseButtons.Left, 1, item.Bounds.Left + item.Width / 2, item.Bounds.Top + item.Height / 2, 0);
            typeof(ToolStrip).GetMethod("OnMouseDown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(strip, new object[] { at });
        }

        // Gives a control that is never shown the keyboard focus, as the window tests give an unshown control a key: Windows'
        // own call on the handle the test made. It returns the window that held the focus, for the test to give it back.
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SetFocus(IntPtr hwnd);

        // Whether every pixel within <paramref name="width"/> of a picture's edge is one colour.
        private static bool EdgeIs(Bitmap bitmap, int width, Color colour)
        {
            for (int y = 0; y < bitmap.Height; y++)
                for (int x = 0; x < bitmap.Width; x++)
                    if ((x < width || y < width || x >= bitmap.Width - width || y >= bitmap.Height - width)
                        && bitmap.GetPixel(x, y).ToArgb() != colour.ToArgb()) return false;
            return true;
        }

        // A toned icon is drawn in the colour it was drawn with; under the pointer it takes IconHover, as the window's icons
        // do (WindowRenderer).
        [Theory]
        [MemberData(nameof(WindowMenusTests.Packs), MemberType = typeof(WindowMenusTests))]
        public void An_icon_keeps_its_colour_at_rest_and_takes_IconHover_under_the_pointer(string pack)
        {
            WindowTheme theme = WindowMenusTests.Theme(pack);
            using (var line = Line(theme, Item("rebarx.issue-count", "3 issues", StatusTone.Warning, opensTab: Tab)))
            {
                ToolStripRenderer renderer = line.Renderer;
                var button = (ToolStripButton)line.Items[1];
                var place = new Rectangle(0, 0, 16, 16);
                using (var icon = new Bitmap(16, 16))
                using (Graphics g = Graphics.FromImage(icon))
                {
                    g.Clear(theme.Background);
                    renderer.DrawItemImage(new ToolStripItemImageRenderEventArgs(g, button, place));
                    Assert.True(Has(icon, theme.Page.WarningText), pack + ": the tone's colour at rest");

                    button.Select();
                    Assert.True(button.Selected);
                    g.Clear(theme.Background);
                    renderer.DrawItemImage(new ToolStripItemImageRenderEventArgs(g, button, place));
                    Assert.True(Has(icon, theme.IconHover), pack + ": IconHover under the pointer");
                    if (theme.IconHover.ToArgb() != theme.Page.WarningText.ToArgb())
                        Assert.False(Has(icon, theme.Page.WarningText), pack + ": no pixel keeps the tone's colour under the pointer");
                }
            }
        }

        // WinForms' base renderer draws an inactive item's words in SystemColors.GrayText and a grey copy of its icon,
        // whatever the theme. The theme's colours are drawn instead, as the window's other strips draw them (#691), and over
        // a hover the hover foreground.
        [Theory]
        [MemberData(nameof(WindowMenusTests.Packs), MemberType = typeof(WindowMenusTests))]
        public void Words_are_muted_at_rest_the_hover_foreground_over_the_hover_and_an_inactive_item_s_in_the_inactive_colour(string pack)
        {
            WindowTheme theme = WindowMenusTests.Theme(pack);
            using (var line = Line(theme,
                Item("rebarx.calculate", "Calculate", StatusTone.Warning, action: new ButtonAction(() => { }, () => false, () => "Open a workbook first")),
                Item("rebarx.write", "Write", action: new ButtonAction(() => { }))))
            {
                ToolStripRenderer renderer = line.Renderer;
                var inactive = (ToolStripButton)line.Items["rebarx.calculate"];
                var button = (ToolStripButton)line.Items["rebarx.write"];
                Assert.False(inactive.Enabled);
                using (var font = new Font("Segoe UI", 28f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var picture = new Bitmap(120, 48))
                using (var icon = new Bitmap(16, 16))
                using (Graphics g = Graphics.FromImage(picture))
                using (Graphics i = Graphics.FromImage(icon))
                {
                    var words = new Rectangle(0, 0, 120, 48);
                    g.Clear(theme.Background);
                    renderer.DrawItemText(new ToolStripItemTextRenderEventArgs(g, button, "IIII", words, theme.MutedForeground, font, TextFormatFlags.Default));
                    Assert.Equal(theme.MutedForeground.ToArgb(), Ink(picture, theme.Background).ToArgb());

                    button.Select();
                    Assert.True(button.Selected);
                    g.Clear(theme.Hover);
                    renderer.DrawItemText(new ToolStripItemTextRenderEventArgs(g, button, "IIII", words, theme.MutedForeground, font, TextFormatFlags.Default));
                    Assert.Equal(theme.HoverForeground.ToArgb(), Ink(picture, theme.Hover).ToArgb());

                    g.Clear(theme.Background);
                    renderer.DrawItemText(new ToolStripItemTextRenderEventArgs(g, inactive, "IIII", words, theme.MutedForeground, font, TextFormatFlags.Default));
                    Assert.Equal(theme.InactiveForeground.ToArgb(), Ink(picture, theme.Background).ToArgb());

                    i.Clear(theme.Background);
                    renderer.DrawItemImage(new ToolStripItemImageRenderEventArgs(i, inactive, new Rectangle(0, 0, 16, 16)));
                    Assert.True(Has(icon, theme.IconDisabled), pack + ": an inactive item's icon in IconDisabled, not WinForms' grey copy of it");
                }
            }
        }

        // The view shows the open page's items (PageOpener.StatusItems), reads them again at a redraw, and follows a redraw
        // to a page of a product that has none.
        [Fact]
        public void The_open_page_s_items_show_in_the_line()
        {
            StatusItem count = Item("rebarx.issue-count", "3 issues", StatusTone.Warning, opensTab: Tab);
            var bodies = new Bodies(Content(new[] { count }, new[] { new SideTab(Tab, "Issues") }));
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, bodies))
            {
                StatusLine line = Line(view);
                Assert.Equal(2, line.Items.Count);
                Assert.True(line.TabStop);
                ToolStripItem item = line.Items["rebarx.issue-count"];
                Assert.Same(count, item.Tag);
                Assert.Equal("3 issues", item.Text);
                Assert.Equal("3 issues", item.AccessibleName);

                // A redraw reads the item again.
                count.Text = "0 issues";
                view.Redraw(Info);
                ToolStripItem read = Line(view).Items["rebarx.issue-count"];
                Assert.Same(count, read.Tag);
                Assert.Equal("0 issues", read.Text);

                // Another page opens, of a product that has no items: the line holds E1 alone, and is no tab stop.
                bodies.Drawn = Content(new StatusItem[0], pages: new WindowPage("rebarx.help", "Help"));
                view.Redraw(Info);
                Assert.Equal("rebarx.help", view.OpenPageId);
                Assert.Single(Line(view).Items);
                Assert.False(Line(view).TabStop);
            }
        }

        [Fact]
        public void A_tab_item_opens_its_tab()
        {
            var content = Content(new[] { Item("rebarx.issue-count", "3 issues", StatusTone.Warning, opensTab: Tab) },
                new[] { new SideTab("rebarx.details", "Details"), new SideTab(Tab, "Issues") });
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, new Bodies(content)))
            {
                Assert.False(view.WidthRoot.SidePaneOpen);
                ToolStripItem button = Assert.IsType<ToolStripButton>(Line(view).Items["rebarx.issue-count"]);
                button.PerformClick();

                Assert.True(view.WidthRoot.SidePaneOpen);
                Assert.True(((ToolStripButton)view.SidePane.Tabs.Items[Tab]).Checked);
                Assert.False(((ToolStripButton)view.SidePane.Tabs.Items["rebarx.details"]).Checked);
                Assert.Equal("Issues", view.SidePane.Header.Items[WindowButtons.TabTitleName].Text);
            }
        }

        [Fact]
        public void A_page_item_opens_its_page()
        {
            var content = Content(new[] { Item("rebarx.inputs", "Inputs", opensPage: "rebarx.inputs.page") },
                pages: new[] { new WindowPage("rebarx.schedule", "Bar schedule"), new WindowPage("rebarx.inputs.page", "Inputs") });
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, new Bodies(content)))
            {
                Assert.Equal("rebarx.schedule", view.OpenPageId);
                Line(view).Items["rebarx.inputs"].PerformClick();
                Assert.Equal("rebarx.inputs.page", view.OpenPageId);
            }
        }

        // The strip items are kept while the list holds the items shown again, the same objects in the same order, and are
        // read again where they are, as TopRow keeps its buttons. A list that differs in one item, or in their order, makes
        // new strip items (the owner of #961's decision at the gate, against #1128's words).
        [Fact]
        public void Showing_the_same_items_again_keeps_the_strip_items()
        {
            StatusItem first = Item("rebarx.calculated", "Written", StatusTone.Info);
            StatusItem second = Item("rebarx.issue-count", "3 issues", StatusTone.Warning, opensTab: Tab);
            var shown = new[] { first, second };
            using (var line = Line(Dark, shown))
            {
                ToolStripItem kept = line.Items["rebarx.calculated"], button = line.Items["rebarx.issue-count"];
                line.ShowItems(shown, Nothing);
                Assert.Same(kept, line.Items["rebarx.calculated"]);
                Assert.Same(button, line.Items["rebarx.issue-count"]);

                // A kept button opens with the open given last, as a new one would.
                var opened = new List<StatusItem>();
                line.ShowItems(shown, opened.Add);
                Assert.Same(button, line.Items["rebarx.issue-count"]);
                button.PerformClick();
                Assert.Equal(new[] { second }, opened);

                // Kept, and read again where they are: an item changed since.
                second.Text = "0 issues";
                line.ShowItems(new[] { first, second }, Nothing);
                Assert.Same(button, line.Items["rebarx.issue-count"]);
                Assert.Equal("0 issues", button.Text);

                // One item changed, in a list of the same shape: the strip items are new objects.
                var other = new[] { first, Item("rebarx.issue-count", "3 issues", StatusTone.Warning, opensTab: Tab) };
                line.ShowItems(other, Nothing);
                Assert.Equal(3, line.Items.Count);
                Assert.NotSame(kept, line.Items["rebarx.calculated"]);
                Assert.NotSame(button, line.Items["rebarx.issue-count"]);

                // The same items in another order too.
                line.ShowItems(new[] { second, first }, Nothing);
                Assert.NotSame(kept, line.Items["rebarx.calculated"]);
                Assert.Equal("rebarx.issue-count", line.Items[1].Name);
            }
        }

        // A strip item taken off the line leaves the line's own list with it, so a refresh (here a new theme, which draws the
        // icons again) draws nothing on it any more: the image it held is the one it holds still, freed, or none at all.
        [Fact]
        public void Showing_new_items_drops_the_old_ones_from_the_refresh()
        {
            using (var line = Line(Light, Item("rebarx.calculated", "Written", StatusTone.Warning)))
            {
                ToolStripItem old = line.Items["rebarx.calculated"];
                Image image = old.Image;
                Assert.NotNull(image);

                line.ShowItems(new[] { Item("rebarx.source", "Piles") }, Nothing);
                Assert.False(line.Items.Cast<ToolStripItem>().Any(part => ReferenceEquals(part, old)), "A's old strip item is still on the line");

                line.ApplyTheme(Dark);
                // Not drawn again: no image, or the very image it held.
                if (old.Image != null) Assert.Same(image, old.Image);
            }
        }

        // A page item's press opens its page, which shows the items again: the same ones, so the button pressed is kept, not
        // freed while its own press still runs.
        [Fact]
        public void Pressing_a_page_item_keeps_its_button()
        {
            var content = Content(new[] { Item("rebarx.inputs", "Inputs", StatusTone.Warning, opensPage: "rebarx.inputs.page") },
                new[] { new SideTab("rebarx.details", "Details"), new SideTab(Tab, "Issues") },
                new WindowPage("rebarx.schedule", "Bar schedule"), new WindowPage("rebarx.inputs.page", "Inputs"));
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, new Bodies(content)))
            {
                ToolStripItem button = Assert.IsType<ToolStripButton>(Line(view).Items["rebarx.inputs"]);
                button.PerformClick();

                Assert.Equal("rebarx.inputs.page", view.OpenPageId);
                Assert.Same(button, Line(view).Items["rebarx.inputs"]);
            }
        }

        private static void Nothing(StatusItem item)
        {
        }

        private static StatusItem Item(string id, string text, StatusTone tone = StatusTone.Neutral, string opensTab = null,
            string opensPage = null, ButtonAction action = null) => new StatusItem(id, text, tone, opensTab, opensPage, action);

        private static string ToneId(StatusTone tone) => "rebarx." + Icons[tone];

        // A tone's colour, as the line draws it: C's for its banners' icons.
        private static Color Tone(WindowTheme theme, StatusTone tone) => tone == StatusTone.Info ? theme.Page.Info
            : tone == StatusTone.Warning ? theme.Page.WarningText
            : tone == StatusTone.Success ? theme.Page.Success : theme.Page.StopText;

        // A line that is never shown, with the items shown.
        private static StatusLine Line(WindowTheme theme, params StatusItem[] items)
        {
            var line = new StatusLine(theme);
            line.ShowItems(items.Length == 0 ? null : items, Nothing);
            return line;
        }

        // The view's status line: the one under the page in the page's column.
        private static StatusLine Line(WindowView view) => view.WidthRoot.PageColumn.Controls.OfType<StatusLine>().Single();

        private static int Rgb(Color c) => c.ToArgb() & 0xFFFFFF;

        // The pixel an icon draws most opaque: its pen's colour, whatever the smoothing does to its edges.
        private static Color Ink(Image image)
        {
            var bitmap = (Bitmap)image;
            Color ink = Color.Transparent;
            for (int y = 0; y < bitmap.Height; y++)
                for (int x = 0; x < bitmap.Width; x++)
                    if (bitmap.GetPixel(x, y).A > ink.A) ink = bitmap.GetPixel(x, y);
            return ink;
        }

        // The colour the most pixels of a picture hold other than its ground: the words' own, whatever their smoothed edges hold.
        private static Color Ink(Bitmap picture, Color ground)
        {
            var counts = new Dictionary<int, int>();
            int most = 0, ink = 0;
            for (int y = 0; y < picture.Height; y++)
                for (int x = 0; x < picture.Width; x++)
                {
                    int argb = picture.GetPixel(x, y).ToArgb();
                    if (argb == ground.ToArgb()) continue;
                    counts[argb] = counts.TryGetValue(argb, out int count) ? count + 1 : 1;
                    if (counts[argb] > most)
                    {
                        most = counts[argb];
                        ink = argb;
                    }
                }
            return Color.FromArgb(ink);
        }

        private static bool SamePicture(Bitmap a, Bitmap b)
        {
            if (a.Size != b.Size) return false;
            for (int y = 0; y < a.Height; y++)
                for (int x = 0; x < a.Width; x++)
                    if (a.GetPixel(x, y) != b.GetPixel(x, y)) return false;
            return true;
        }

        private static bool Has(Bitmap bitmap, Color colour)
        {
            for (int y = 0; y < bitmap.Height; y++)
                for (int x = 0; x < bitmap.Width; x++)
                    if (bitmap.GetPixel(x, y).ToArgb() == colour.ToArgb()) return true;
            return false;
        }

        private static bool AllAre(Bitmap bitmap, Color colour) => AllAre(bitmap, new Rectangle(Point.Empty, bitmap.Size), colour);

        // Whether every pixel of a box of a picture is one colour.
        private static bool AllAre(Bitmap bitmap, Rectangle box, Color colour)
        {
            for (int y = box.Top; y < box.Bottom; y++)
                for (int x = box.Left; x < box.Right; x++)
                    if (bitmap.GetPixel(x, y).ToArgb() != colour.ToArgb()) return false;
            return true;
        }

        // A product's content: one group, one element, with the pages given (Bar schedule alone where none is), its tabs and
        // its status items.
        private static WindowContent Content(StatusItem[] items, SideTab[] tabs = null, params WindowPage[] pages)
        {
            IEnumerable<WindowPage> shown = pages.Length == 0 ? new[] { new WindowPage("rebarx.schedule", "Bar schedule") } : pages;
            return new WindowContent(
                new[] { new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { new PageElement("rebarx.piles", "Piles", shown) }) },
                tabs, items);
        }

        private static readonly mbi.platform.hosting.ShellViewInfo Info = new mbi.platform.hosting.ShellViewInfo("RebarX", null, "Book1");

        // A view over a window that is never shown, as WindowMenusTests.OpenView makes it.
        private static WindowView OpenView(TestWindow window, int width, Bodies bodies)
        {
            var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi());
            IntPtr unused = window.Handle;
            window.SetContent(view.Root);
            view.Show(bodies.Content, bodies, Info);
            window.ClientSize = new Size(width, 600);
            return view;
        }

        private sealed class TestWindow : mbi.platform.hosting.ShellWindow
        {
            private readonly Form _owner;

            public TestWindow() : this(new Form { ShowInTaskbar = false })
            {
            }

            private TestWindow(Form owner) : base(new Platform.Tests.Hosting.FakeShellWindowApi(), owner.Handle, 600, 400)
            {
                _owner = owner;
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing) _owner.Dispose();
            }

            protected override void ShowCore(IWin32Window owner)
            {
            }
        }

        // The product's content for the view: what Redraw reads, which a test changes before it redraws.
        private sealed class Bodies : mbi.platform.hosting.IShellContent
        {
            public Bodies(WindowContent content)
            {
                Drawn = content;
            }

            public WindowContent Drawn { get; set; }

            public WindowContent Content => Drawn;

            public Control CreateTabBody(string tabId) => null;

            public Control CreatePageBody(string pageId) => null;

            public System.Threading.Tasks.Task<mbi.platform.validation.FindingSet> ValidateAsync(mbi.platform.editing.WorkbookSnapshot snapshot,
                System.Threading.CancellationToken cancellation) => System.Threading.Tasks.Task.FromResult(mbi.platform.validation.FindingSet.Empty);

            public void Dispose()
            {
            }
        }
    }
}
