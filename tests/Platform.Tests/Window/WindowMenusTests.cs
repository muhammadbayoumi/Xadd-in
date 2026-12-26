using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;
using ButtonState = mbi.window.core.ButtonState;

namespace Platform.Tests.Window
{
    /// <summary>
    /// A2 and the menus G1, G4 and ⋯ More (W-S6 part 5a, #961): one menu builder for every window menu (#964), the item
    /// the keyboard is on ringed at 3:1 (#968), the places the owner took out not drawn (#961 -7868595598, point 6), and A2's
    /// title, its ⌄ and the page's actions in the top row. No window is shown.
    /// </summary>
    public class WindowMenusTests
    {
        public static readonly TheoryData<string> Packs = new TheoryData<string> { "clay.light", "clay.dark", "supabase.light", "supabase.dark", "contrast" };

        // The pack a name in Packs stands for: PackRegistry's for the four packs, null for "contrast", which is no pack.
        internal static Pack PackOf(string pack)
        {
            switch (pack)
            {
                case "clay.dark": return PackRegistry.ClayDark;
                case "supabase.light": return PackRegistry.SupabaseLight;
                case "supabase.dark": return PackRegistry.SupabaseDark;
                case "contrast": return null;
                default: return PackRegistry.ClayLight;
            }
        }

        // The theme a name in Packs stands for: Windows' own for "contrast", else the pack's.
        internal static WindowTheme Theme(string pack) =>
            pack == "contrast" ? WindowTheme.Contrast() : WindowTheme.From(PackOf(pack));

        private static WindowTheme Light => Theme("clay.light");

        // The items a menu shows, a separator written "|", a line written by its name.
        private static string Shape(ContextMenuStrip menu) =>
            string.Join(" ", menu.Items.Cast<ToolStripItem>().Select(i => i is ToolStripSeparator ? "|" : i.Name));

        [Fact]
        public void G4_says_who_is_signed_in_then_its_groups_and_Log_out_alone()
        {
            var images = new List<Image>();
            using (ContextMenuStrip menu = WindowMenus.Account(new ButtonPart("G4", id => null), "Muhammad · Pro", Light, 96, images))
            {
                Assert.Equal("g4.who | g4.settings g4.usage g4.language g4.help g4.feedback | g4.log-out", Shape(menu));
                ToolStripItem who = menu.Items["g4.who"];
                Assert.IsType<ToolStripLabel>(who);
                Assert.Equal("Muhammad · Pro", who.Text);
                Assert.Equal(AccessibleRole.StaticText, who.AccessibleRole);
                // Help opens a submenu whose items are not named yet: its sign shows, and it stays inactive.
                var help = (ToolStripMenuItem)menu.Items["g4.help"];
                Assert.True(help.HasDropDownItems);
                Assert.False(help.Enabled);
                Assert.Equal("Settings", menu.Items["g4.settings"].Text);
                Assert.Equal("Send feedback", menu.Items["g4.feedback"].Text);
            }
            foreach (Image i in images) i.Dispose();
        }

        [Fact]
        public void G4_draws_no_line_where_nobody_is_named_and_puts_a_product_s_own_before_Log_out()
        {
            var g4 = new ButtonPart("G4", id => null);
            g4.AddOwn(new PageAction("rebarx.licence", "RebarX licence", null, new ButtonAction(() => { })));
            var images = new List<Image>();
            using (ContextMenuStrip menu = WindowMenus.Account(g4, null, Light, 96, images))
            {
                Assert.Equal("g4.settings g4.usage g4.language g4.help g4.feedback | rebarx.licence | g4.log-out", Shape(menu));
                // A product's item that names no glyph is drawn with its words alone, and acts.
                ToolStripItem own = menu.Items["rebarx.licence"];
                Assert.Null(own.Image);
                Assert.True(own.Enabled);
                Assert.Equal("RebarX licence", own.Text);
            }
            foreach (Image i in images) i.Dispose();
        }

        [Fact]
        public void The_places_the_owner_took_out_are_in_no_menu()
        {
            var images = new List<Image>();
            using (ContextMenuStrip g4 = WindowMenus.Account(new ButtonPart("G4", id => null), "A", Light, 96, images))
            using (ContextMenuStrip g1 = WindowMenus.Title(new ButtonPart("G1", id => null), Light, 96, images))
            {
                string[] names = g4.Items.Cast<ToolStripItem>().Concat(g1.Items.Cast<ToolStripItem>()).Select(i => i.Name).ToArray();
                foreach (string gone in new[] { "g4.upgrade", "g4.get-apps", "g1.open-in-web", "g1.install-as-app" })
                    Assert.DoesNotContain(gone, names);
            }
            foreach (Image i in images) i.Dispose();
        }

        [Fact]
        public void G1_groups_its_rows_with_a_product_s_own_first_and_Delete_last_and_alone()
        {
            var g1 = new ButtonPart("G1", id => null);
            g1.AddOwn(new PageAction("rebarx.recognize", "Recognize again", "rotate-cw", new ButtonAction(() => { })));
            var images = new List<Image>();
            using (ContextMenuStrip menu = WindowMenus.Title(g1, Light, 96, images))
            {
                Assert.Equal("rebarx.recognize | g1.share g1.export | g1.pin g1.rename g1.duplicate"
                    + " | g1.add-to-project g1.refresh g1.details g1.give-feedback | g1.delete", Shape(menu));
                Assert.True(((ToolStripMenuItem)menu.Items["g1.add-to-project"]).HasDropDownItems);
                Assert.True(((ToolStripMenuItem)menu.Items["g1.details"]).HasDropDownItems);
                Assert.False(((ToolStripMenuItem)menu.Items["g1.refresh"]).HasDropDownItems);
                // Every window item waits: inactive, with its reason as the accessible description.
                ToolStripItem share = menu.Items["g1.share"];
                Assert.False(share.Enabled);
                Assert.Equal(WindowWords.NotDecided, share.AccessibleDescription);
                Assert.NotNull(share.Image);
            }
            foreach (Image i in images) i.Dispose();
        }

        // Delete takes the pack's destructive colour while a product gives it an action (oxygen#7, buttons.md, row G1:
        // "Last, alone, in red"), and its words clear 4.5:1 on the popover and on the hover (WCAG 2.2, 1.4.3).
        [Theory]
        [MemberData(nameof(Packs))]
        public void Delete_is_drawn_in_the_destructive_colour_while_it_can_act(string pack)
        {
            WindowTheme theme = Theme(pack);
            var g1 = new ButtonPart("G1", id => null);
            g1.PlaceOf(g1.Rows.Single(r => r.Code == "G1.6")).Put(new PageAction("rebarx.delete", "Delete the schedule", "trash-2", new ButtonAction(() => { })));
            var images = new List<Image>();
            using (ContextMenuStrip menu = WindowMenus.Title(g1, theme, 96, images))
            {
                ToolStripItem delete = menu.Items["rebarx.delete"];
                Assert.True(delete.Enabled);
                Assert.Same(WindowRenderer.Destructive, delete.Tag);
                Assert.Equal("Delete the schedule", delete.Text);
            }
            foreach (Image i in images) i.Dispose();
            Assert.True(Ratio(theme.Page.StopText, theme.Page.Popover) >= 4.5, "Delete's words on the popover");
            Assert.True(Ratio(theme.Page.StopText, theme.Hover) >= 4.5, "Delete's words on the hover");
        }

        // #968, the owner's choice ("Lighter red on hover"): over the menu's hover fill, Delete's words are at 4.5:1 or more
        // (WCAG 2.2, 1.4.3). Clay light, Supabase light and Supabase dark keep their StopText, which clears it there. Clay
        // dark's #EE8884 measures 4.47:1 on its fill, so it takes the literal #EF8C88, its hue lightened, at 4.62:1. A
        // contrast theme takes HighlightText, Windows' own words on Highlight, as every other item does (#2016).
        [Theory]
        [MemberData(nameof(Packs))]
        public void Delete_s_words_over_the_hover_are_the_lighter_red_at_4_5_to_1(string pack)
        {
            WindowTheme theme = Theme(pack);
            Color expected = pack == "clay.dark" ? Color.FromArgb(0xEF, 0x8C, 0x88)
                : pack == "contrast" ? SystemColors.HighlightText
                : theme.Page.StopText;
            Assert.Equal(expected, theme.Page.StopTextHover);
            // The system colours here are those of a Windows with no contrast theme on, where this pair is not used.
            if (pack != "contrast") Assert.True(Ratio(theme.Page.StopTextHover, theme.Page.PopoverHover) >= 4.5, "Delete's words on the hover");
            else Assert.Equal((SystemColors.Highlight, theme.HoverForeground), (theme.Page.PopoverHover, theme.Page.StopTextHover));
        }

        // Windows 11's four contrast themes (C:\Windows\Resources\Ease of Access Themes): Hilight, HilightText, WindowText.
        [Theory]
        [InlineData("hc1", 0xA1BFDE, 0x212D3B, 0xFFFFFF)]
        [InlineData("hc2", 0xD6B4FD, 0x2B2B2B, 0xFFFFFF)]
        [InlineData("hcblack", 0x8EE3F0, 0x263B50, 0xFFFFFF)]
        [InlineData("hcwhite", 0x903909, 0xFFF5E3, 0x3D3D3D)]
        public void In_Windows_contrast_themes_HighlightText_reads_on_Highlight_and_WindowText_does_not(string name, int highlight, int highlightText, int windowText)
        {
            Color On(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));
            Assert.True(Ratio(On(highlightText), On(highlight)) >= 4.5, name);
            Assert.True(Ratio(On(windowText), On(highlight)) < 2, name);
        }

        [Fact]
        public void Delete_left_waiting_is_greyed_like_every_other_item()
        {
            var images = new List<Image>();
            using (ContextMenuStrip menu = WindowMenus.Title(new ButtonPart("G1", id => null), Light, 96, images))
            {
                ToolStripItem delete = menu.Items["g1.delete"];
                Assert.False(delete.Enabled);
                // The tag marks the item; the renderer draws an inactive item in the pack's inactive colour first.
                Assert.Same(WindowRenderer.Destructive, delete.Tag);
            }
            foreach (Image i in images) i.Dispose();
        }

        // #964: every window menu comes from one builder, in the popover's fills; #968: the item the keyboard or the pointer
        // is on is ringed in the focus colour, at 3:1 on the popover (WCAG 2.2, 1.4.11 and 2.4.7).
        [Theory]
        [MemberData(nameof(Packs))]
        public void Every_window_menu_has_the_popover_s_fills_and_rings_its_current_item_at_3_to_1(string pack)
        {
            WindowTheme theme = Theme(pack);
            var images = new List<Image>();
            var menus = new[]
            {
                WindowMenus.Account(new ButtonPart("G4", id => null), "A", theme, 96, images),
                WindowMenus.Title(new ButtonPart("G1", id => null), theme, 96, images),
                WindowMenus.More(new ButtonSlot[0], theme, 96, images),
                PaneMenus.MoveTo(new ButtonPart("G6", id => null), false, false, theme, 96, images),
                PaneMenus.TabKinds(new SideTab[0], null, new ButtonPart("G5", id => null), id => { }, theme, 96, images),
            };
            foreach (ContextMenuStrip menu in menus)
            {
                var renderer = Assert.IsType<WindowRenderer>(menu.Renderer);
                var table = Assert.IsType<MenuColours>(renderer.ColorTable);
                Assert.Equal(theme.Page.Popover, table.ToolStripDropDownBackground);
                Assert.Equal(theme.Page.Popover, menu.BackColor);
                Assert.Equal(theme.Focus, table.MenuItemBorder);
                Assert.Equal(theme.Border, table.MenuBorder);
                menu.Dispose();
            }
            foreach (Image i in images) i.Dispose();
            Assert.True(Ratio(theme.Focus, theme.Page.Popover) >= 3, "the current item's ring on the popover");
            Assert.True(Ratio(theme.Focus, theme.Hover) >= 3, "the ring on the hover it encloses");
            Assert.True(Ratio(theme.MutedForeground, theme.Page.Popover) >= 4.5, "G4.1's line");
        }

        // #968: a window menu is drawn on the popover, so its hover, press and check fills are the pack's accent laid over the
        // popover, where the item lies, not over the window's background as a strip's hover is. The ring encloses that fill
        // at 3:1, and an item's words sit on it at 4.5:1 in the four packs (WCAG 2.2, 1.4.3, 1.4.11 and 2.4.7); the guard at
        // the end says why a contrast theme is not asked for the words.
        [Theory]
        [MemberData(nameof(Packs))]
        public void Every_window_menu_s_hover_press_and_check_fills_are_the_accent_over_the_popover(string pack)
        {
            WindowTheme theme = Theme(pack);
            Color expected = pack == "contrast" ? SystemColors.Highlight
                : PackColours.Over(theme.Page.Popover, new WinFormsColors(PackOf(pack).Colors).Accent);
            Assert.Equal(expected, theme.Page.PopoverHover);
            var images = new List<Image>();
            var menus = new[]
            {
                WindowMenus.Account(new ButtonPart("G4", id => null), "A", theme, 96, images),
                WindowMenus.Title(new ButtonPart("G1", id => null), theme, 96, images),
                WindowMenus.More(new ButtonSlot[0], theme, 96, images),
                PaneMenus.MoveTo(new ButtonPart("G6", id => null), false, false, theme, 96, images),
                PaneMenus.TabKinds(new SideTab[0], null, new ButtonPart("G5", id => null), id => { }, theme, 96, images),
            };
            foreach (ContextMenuStrip menu in menus)
            {
                var renderer = Assert.IsType<WindowRenderer>(menu.Renderer);
                var table = Assert.IsType<MenuColours>(renderer.ColorTable);
                Assert.Equal(theme.Page.PopoverHover, table.MenuItemSelected);
                Assert.Equal(theme.Page.PopoverHover, table.MenuItemSelectedGradientBegin);
                Assert.Equal(theme.Page.PopoverHover, table.MenuItemSelectedGradientEnd);
                Assert.Equal(theme.Page.PopoverHover, table.MenuItemPressedGradientBegin);
                Assert.Equal(theme.Page.PopoverHover, table.MenuItemPressedGradientMiddle);
                Assert.Equal(theme.Page.PopoverHover, table.MenuItemPressedGradientEnd);
                Assert.Equal(theme.Page.PopoverHover, table.CheckBackground);
                Assert.Equal(theme.Page.PopoverHover, table.CheckSelectedBackground);
                Assert.Equal(theme.Page.PopoverHover, table.CheckPressedBackground);
                Assert.Equal(theme.Page.PopoverHover, table.ButtonSelectedBorder);
                menu.Dispose();
            }
            foreach (Image i in images) i.Dispose();
            Assert.True(Ratio(theme.Focus, theme.Page.PopoverHover) >= 3, "the ring on the hover it encloses");
            // In a contrast theme an item's words on the hover are Windows' own pair, HighlightText on Highlight (4.4989:1
            // with Windows' default colours), which the window draws as the profile keeps contrast themes native; this task
            // does not change it.
            if (pack != "contrast")
                Assert.True(Ratio(theme.HoverForeground, theme.Page.PopoverHover) >= 4.5, "an item's words on the hover");
        }

        [Fact]
        public void More_lists_the_page_s_other_actions_in_its_order_and_each_presses_its_own()
        {
            var pressed = new List<string>();
            var a2 = new ButtonPart("A2", id => null);
            var opener = new PageOpener(a2, new ButtonPart("D2", id => null));
            var page = new WindowPage("rebarx.schedule", "Bar schedule", new[]
            {
                new PageAction("rebarx.write", "Write schedule", null, new ButtonAction(() => pressed.Add("write"), emphasis: ButtonEmphasis.Primary)),
                new PageAction("rebarx.recognize", "Recognize again", "rotate-cw", new ButtonAction(() => pressed.Add("recognize"))),
                new PageAction("rebarx.copy", "Copy the schedule", null, new ButtonAction(() => pressed.Add("copy"))),
            });
            opener.Open(Content(page), "rebarx.schedule");
            var images = new List<Image>();
            using (ContextMenuStrip menu = WindowMenus.More(opener.MorePlaces, Light, 96, images))
            {
                Assert.Equal("rebarx.recognize rebarx.copy", Shape(menu));
                Assert.Equal("Recognize again", menu.Items["rebarx.recognize"].Text);
                Assert.NotNull(menu.Items["rebarx.recognize"].Image);
                Assert.Null(menu.Items["rebarx.copy"].Image);
                menu.Items["rebarx.copy"].PerformClick();
            }
            foreach (Image i in images) i.Dispose();
            Assert.Equal(new[] { "copy" }, pressed);
        }

        // G2 (#994): A2's main action and an item of ⋯ More that ask first go through the window's confirm, and run on a yes.
        [Fact]
        public void A2_s_main_action_and_a_More_item_that_ask_first_go_through_the_window_s_confirm()
        {
            var pressed = new List<string>();
            var asked = new List<string>();
            var page = new WindowPage("rebarx.schedule", "Bar schedule", new[]
            {
                new PageAction("rebarx.delete", "Delete schedule", null, new ButtonAction(() => pressed.Add("delete"),
                    emphasis: ButtonEmphasis.Primary, confirm: new ConfirmRequest("Delete schedule?", null, "Delete"))),
                new PageAction("rebarx.clear", "Clear marks", "rotate-cw", new ButtonAction(() => pressed.Add("clear"),
                    confirm: new ConfirmRequest("Clear marks?", null, "Clear"))),
            });
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, Content(page)))
            {
                SlotPress.SetAsker(window, (r, e) => { asked.Add(r.Title); return true; });
                Top(view).A2End.Items[WindowButtons.MainId].PerformClick();
                Assert.Equal(new[] { "Delete schedule?" }, asked);
                Assert.Equal(new[] { "delete" }, pressed);
            }

            // A menu item (⋯ More, G1) on a menu the window opens from one of its controls, as ShowMenu does.
            var images = new List<Image>();
            using (var window = new Form { ShowInTaskbar = false })
            using (var button = new Button())
            using (var menu = new ContextMenuStrip())
            {
                window.Controls.Add(button);
                window.Show();
                var slot = new ButtonSlot(ButtonScope.PerProduct, "rebarx.clear", "rotate-cw", new ButtonAction(() => pressed.Add("clear"),
                    confirm: new ConfirmRequest("Clear marks?", null, "Clear")));
                menu.Items.Add(WindowMenus.Item(slot, "Clear marks", Theme("clay.light"), 96, images));
                menu.Show(button, Point.Empty);
                SlotPress.SetAsker(window, (r, e) => { asked.Add(r.Title); return true; });
                menu.Items["rebarx.clear"].PerformClick();
                menu.Close();
            }
            foreach (Image i in images) i.Dispose();
            Assert.Equal(new[] { "Delete schedule?", "Clear marks?" }, asked);
            Assert.Equal(new[] { "delete", "clear" }, pressed);
        }

        // A2 in the window (#961): the open page's title beside the ⌄ that opens G1, its main action, and ⋯ More while it
        // has other actions; B2 opens G4.
        [Fact]
        public void A2_shows_the_open_page_s_title_its_main_action_and_More_and_each_opens_its_menu()
        {
            var pressed = new List<string>();
            var page = new WindowPage("rebarx.schedule", "Bar schedule", new[]
            {
                new PageAction("rebarx.write", "Write schedule", null, new ButtonAction(() => pressed.Add("write"), emphasis: ButtonEmphasis.Primary)),
                new PageAction("rebarx.recognize", "Recognize again", "rotate-cw", new ButtonAction(() => pressed.Add("recognize"))),
            });
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, Content(page)))
            {
                TopRow top = Top(view);
                Assert.Equal("Bar schedule", top.A2.Items[WindowButtons.TitleTextName].Text);
                Assert.True(top.A2.Items[WindowButtons.TitleMenuId].Available);
                ToolStripItem main = top.A2End.Items[WindowButtons.MainId];
                Assert.Equal("Write schedule", main.Text);
                main.PerformClick();
                Assert.Equal(new[] { "write" }, pressed);
                // A2.3 is the page's export (#1191): a page that sets none draws nothing there, and Share is gone.
                Assert.False(top.A2End.Items[WindowButtons.ShareId].Available);
                Assert.True(top.A2End.Items[WindowButtons.MoreId].Available);

                using (ContextMenuStrip g1 = view.ShowMenu(WindowButtons.TitleMenuId, stayOpen: true))
                    Assert.Equal("Page menu", g1.AccessibleName);
                using (ContextMenuStrip more = view.ShowMenu(WindowButtons.MoreId, stayOpen: true))
                    Assert.Equal("rebarx.recognize", Shape(more));
                using (ContextMenuStrip g4 = view.ShowMenu(WindowButtons.AccountId, stayOpen: true))
                {
                    // Nobody is signed in: G4.1 draws no line, and never the product's name in its place.
                    Assert.Null(g4.Items[WindowButtons.AccountLineName]);
                    Assert.Equal("g4.settings", g4.Items[0].Name);
                    // G4.2 Settings and G4.4 Language open F, which part 5b builds: until then they wait, with their reason.
                    foreach (string waiting in new[] { "g4.settings", "g4.language" })
                    {
                        Assert.False(g4.Items[waiting].Enabled, waiting);
                        Assert.Equal(WindowWords.NotDecided, g4.Items[waiting].AccessibleDescription);
                    }
                }
                Assert.Throws<ArgumentException>(() => view.ShowMenu("a1.menu"));
            }
        }

        [Fact]
        public void A_page_without_other_actions_hides_More_and_one_without_a_main_action_leaves_A2_2_out()
        {
            var page = new WindowPage("rebarx.schedule", "Bar schedule");
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, Content(page)))
            {
                TopRow top = Top(view);
                Assert.False(top.A2End.Items[WindowButtons.MainId].Available);
                Assert.False(top.A2End.Items[WindowButtons.MoreId].Available);
                Assert.False(top.A2End.Items[WindowButtons.ShareId].Available);
            }
        }

        [Fact]
        public void A_title_longer_than_its_room_ends_in_an_ellipsis_and_its_tooltip_holds_it_whole()
        {
            string title = "Bar bending schedule for the piles of the north abutment";
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 600, Content(new WindowPage("rebarx.schedule", title))))
            {
                TopRow top = Top(view);
                ToolStripItem words = top.A2.Items[WindowButtons.TitleTextName];
                Assert.EndsWith("\u2026", words.Text);
                Assert.True(words.Text.Length < title.Length);
                Assert.Equal(title, words.ToolTipText);
                Assert.Equal(title, words.AccessibleName);
                // The title stops before the room to drag by, and the actions keep theirs.
                Assert.True(top.A2End.Left - top.A2.Right >= mbi.platform.hosting.DpiScale.ToPixels(80, 96),
                    "room to drag by: " + (top.A2End.Left - top.A2.Right));
                Assert.True(top.A2End.Right <= top.End.Left);
                // 1000 px, not more: Windows keeps a window within the screen's track size, and CI's screen is small.
                window.ClientSize = new Size(1000, 600);
                Assert.Equal(1000, window.ClientSize.Width);
                Assert.Equal(title, words.Text);
            }
        }

        // The drawn frame's hit test (W-S6 part 1): A2's items take the press; the room between them moves the window. The
        // row stands alone, its handle parked by WinForms in its hidden parking window: in a window that is not shown, the
        // strips report Visible false and the row has no handle, so the hit test would answer before it reached the items
        // (#1020's gate, tests SHOULD-2). No window is shown.
        [Fact]
        public void A2_s_items_are_the_client_s_and_the_room_between_drags_the_window()
        {
            using (var top = new TopRow(Light, new ButtonPart("A1", id => null), new DrawnFrameTests.FakeApi()))
            {
                top.PutPageButtons(new ButtonPart("A2", id => null));
                top.ShowPage("Bar schedule");
                top.ApplyDpi(96);
                top.Width = 1100;
                IntPtr unused = top.Handle;
                top.PerformLayout();
                Assert.True(top.IsHandleCreated);
                Assert.Equal(DrawnFrame.HTCLIENT, top.ZoneAt(OnItem(top, top.A2, WindowButtons.TitleMenuId)));
                Assert.Equal(DrawnFrame.HTCLIENT, top.ZoneAt(OnItem(top, top.A2End, WindowButtons.ShareId)));
                Point between = top.PointToScreen(new Point((top.A2.Right + top.A2End.Left) / 2, top.Height / 2));
                Assert.Equal(DrawnFrame.HTCAPTION, top.ZoneAt(between));
            }
        }

        [Fact]
        public void No_page_draws_no_title_and_no_page_menu()
        {
            var empty = new WindowContent(new PageGroup[0]);
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, empty))
            {
                TopRow top = Top(view);
                Assert.False(top.A2.Items[WindowButtons.TitleTextName].Available);
                Assert.False(top.A2.Items[WindowButtons.TitleMenuId].Available);
                Assert.False(top.A2End.Items[WindowButtons.MainId].Available);
            }
        }

        [Fact]
        public void G4_in_the_window_names_who_is_signed_in()
        {
            var info = new mbi.platform.hosting.ShellViewInfo("RebarX", null, "Book1", new mbi.platform.hosting.ShellAccount("Muhammad", "Pro"));
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, Content(new WindowPage("rebarx.schedule", "Bar schedule")), info))
            using (ContextMenuStrip g4 = view.ShowMenu(WindowButtons.AccountId, stayOpen: true))
                Assert.Equal("Muhammad \u00B7 Pro", g4.Items[WindowButtons.AccountLineName].Text);
        }

        // TopRow's constructor and WindowView's both put the row at 96 on a 100 % display: the second call must leave A2
        // a font it can still measure and draw with (#1020's gate, performance MUST-1).
        [Fact]
        public void A2_keeps_a_live_font_when_the_row_is_put_at_the_same_DPI_again()
        {
            using (var top = new TopRow(Light, new ButtonPart("A1", id => null), new DrawnFrameTests.FakeApi()))
            {
                top.ApplyDpi(96);
                top.ApplyDpi(96);
                foreach (Font font in new[] { top.A2.Font, top.A2End.Font, top.A2.Items[WindowButtons.TitleTextName].Font })
                {
                    Assert.True(font.GetHeight() > 0);
                    Assert.True(TextRenderer.MeasureText("Write schedule", font).Width > 0);
                }
                top.ApplyDpi(144);
                Assert.True(top.A2End.Font.GetHeight() > 0);
                Assert.True(top.A2.Items[WindowButtons.TitleTextName].Font.GetHeight() > 0);
            }
        }

        // A2.3, the page's export (#1191; the seam agreed on #1167): a native split button, the export's label on its main
        // part, its alternatives in the menu its chevron opens, named «Export options».
        private static PageAction ExportOf(Action pdf, Action cad, Func<bool> pdfCan = null, Func<bool> cadCan = null) =>
            new PageAction("rebarx.export-pdf", "Export PDF", null, new ButtonAction(pdf, pdfCan), new[]
            {
                new PageAction("rebarx.export-cad", "Export CAD (DWG + DXF)", null, new ButtonAction(cad, cadCan)),
            });

        [Fact]
        public void A_page_s_export_is_a_split_button_at_A2_3_whose_chevron_lists_its_alternatives()
        {
            var pressed = new List<string>();
            var page = new WindowPage("rebarx.drawing", "Drawing", export: ExportOf(() => pressed.Add("pdf"), () => pressed.Add("cad")));
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, Content(page)))
            {
                TopRow top = Top(view);
                var split = Assert.IsType<ExportSplit>(top.A2End.Items[WindowButtons.ShareId]);
                Assert.True(split.Available);
                Assert.True(split.Enabled);
                Assert.True(split.MainActive);
                Assert.Equal("Export PDF", split.Text);
                Assert.Equal("Export PDF", split.AccessibleName);
                Assert.Equal("Export PDF", split.ToolTipText);
                // It sits between A2.2's place and ⋯ More's, in A2.end, as Share did.
                Assert.Equal(top.A2End.Items.IndexOf(top.A2End.Items[WindowButtons.MainId]) + 1, top.A2End.Items.IndexOf(split));
                Assert.Equal(WindowWords.ExportOptions, split.DropDown.AccessibleName);
                Assert.Equal(new[] { "rebarx.export-cad" }, split.DropDownItems.Cast<ToolStripItem>().Select(i => i.Name));
                Assert.Equal("Export CAD (DWG + DXF)", split.DropDownItems[0].Text);
                Assert.True(split.DropDownItems[0].Enabled);

                split.PerformButtonClick();
                split.DropDownItems[0].PerformClick();
                Assert.Equal(new[] { "pdf", "cad" }, pressed);
            }
        }

        [Fact]
        public void The_split_s_main_part_and_chevron_take_the_keyboard_and_carry_their_names()
        {
            var pressed = new List<string>();
            // A main action before the split, so the split does not start its strip and its chevron's place is offset.
            var page = new WindowPage("rebarx.drawing", "Drawing",
                actions: new[] { new PageAction("rebarx.write", "Write", null, new ButtonAction(() => { }, emphasis: ButtonEmphasis.Primary)) },
                export: ExportOf(() => pressed.Add("pdf"), () => pressed.Add("cad")));
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, Content(page)))
            {
                TopRow top = Top(view);
                var split = (ExportSplit)top.A2End.Items[WindowButtons.ShareId];
                Assert.True(split.Bounds.Left > 0);
                // F6 and Tab reach A2.end, a tab stop, and the split is one of its items the arrows move to.
                Assert.True(top.A2End.TabStop);
                Assert.True(split.CanSelect);

                // Enter presses the main part; the Down arrow opens the chevron's menu, as Windows' split button does.
                Assert.True(DialogKey(split, Keys.Enter));
                Assert.Equal(new[] { "pdf" }, pressed);
                Assert.True(DialogKey(split, Keys.Down));
                Assert.True(split.DropDown.Visible);
                split.HideDropDown();

                // A screen reader reads a split button named by the export, whose one child is the chevron, «Export options».
                AccessibleObject reader = split.AccessibilityObject;
                Assert.Equal(AccessibleRole.SplitButton, reader.Role);
                Assert.Equal(WindowWords.Press, reader.DefaultAction);
                Assert.Equal("Export PDF", reader.Name);
                Assert.Equal(1, reader.GetChildCount());
                AccessibleObject chevron = reader.GetChild(0);
                Assert.Equal(WindowWords.ExportOptions, chevron.Name);
                Assert.Equal(AccessibleRole.ButtonDropDown, chevron.Role);
                Assert.Same(reader, chevron.Parent);
                Assert.True((chevron.State & AccessibleStates.Collapsed) != 0);
                Assert.True((chevron.State & AccessibleStates.Focusable) != 0);
                Assert.True((chevron.State & (AccessibleStates.Unavailable | AccessibleStates.Invisible)) == 0);
                // The chevron's place on the screen: the split's right end, as wide as its drop-down part. The split's own
                // accessible bounds are empty in a window never shown, so its place is read from its strip.
                Rectangle whole = top.A2End.RectangleToScreen(split.Bounds);
                Rectangle part = chevron.Bounds;
                Assert.Equal(split.DropDownButtonWidth, part.Width);
                Assert.Equal(whole.Left + split.DropDownButtonBounds.Left, part.Left);
                Assert.True(part.Left > whole.Left && part.Right <= whole.Right, part + " in " + whole);
                // The drop-down part is as wide as an icon button, 28 at 96 DPI (#1194's mock-up).
                Assert.Equal(28, split.DropDownButtonWidth);
                Assert.Equal(WindowWords.Open, chevron.DefaultAction);
                chevron.DoDefaultAction();
                Assert.True(split.DropDown.Visible);
                Assert.True((chevron.State & AccessibleStates.Expanded) != 0);
                Assert.Equal(WindowWords.Close, chevron.DefaultAction);
                chevron.DoDefaultAction();
                Assert.False(split.DropDown.Visible);
                reader.DoDefaultAction();
                Assert.Equal(new[] { "pdf", "pdf" }, pressed);
            }
        }

        [Fact]
        public void A_main_command_that_cannot_act_leaves_the_chevron_to_its_alternatives_and_says_why()
        {
            var pressed = new List<string>();
            bool cadCan = true;
            var page = new WindowPage("rebarx.drawing", "Drawing",
                export: ExportOf(() => pressed.Add("pdf"), () => pressed.Add("cad"), () => false, () => cadCan));
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, Content(page)))
            {
                TopRow top = Top(view);
                var split = (ExportSplit)top.A2End.Items[WindowButtons.ShareId];
                Assert.True(split.Enabled);
                Assert.False(split.MainActive);
                Assert.Equal(WindowWords.NotDecided, split.AccessibleDescription);
                Assert.Equal("Export PDF\n" + WindowWords.NotDecided, split.ToolTipText);
                // A press on the inactive main part runs nothing, and the row's redraw keeps the split selected: its Enabled
                // is written once, never turned off and on again (WinForms clears a selection when an item is turned off).
                split.Select();
                Assert.True(split.Selected);
                split.PerformButtonClick();
                Assert.Empty(pressed);
                Assert.True(split.Selected, "the redraw dropped the split's selection");

                // The alternatives' states are read again as the menu opens.
                cadCan = false;
                split.ShowDropDown();
                Assert.False(split.DropDownItems[0].Enabled);
                split.HideDropDown();
            }
            cadCan = false;
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, Content(page)))
            {
                // Neither can act: the whole button is inactive, and its chevron says so and opens nothing.
                var split = (ExportSplit)Top(view).A2End.Items[WindowButtons.ShareId];
                Assert.False(split.Enabled);
                AccessibleObject chevron = split.AccessibilityObject.GetChild(0);
                Assert.True((chevron.State & AccessibleStates.Unavailable) != 0);
                chevron.DoDefaultAction();
                Assert.False(split.DropDown.Visible);
            }
        }

        // A new theme or DPI gives the split a new menu in its look, and frees the old one; the icon margin shows only where an
        // alternative has an icon.
        [Fact]
        public void A_new_theme_or_DPI_remakes_the_split_s_menu_and_the_icon_margin_follows_the_icons()
        {
            var plain = new WindowPage("rebarx.drawing", "Drawing", export: ExportOf(() => { }, () => { }));
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, Content(plain)))
            {
                TopRow top = Top(view);
                var split = (ExportSplit)top.A2End.Items[WindowButtons.ShareId];
                Assert.False(((ToolStripDropDownMenu)split.DropDown).ShowImageMargin);
                ToolStripDropDown first = split.DropDown;
                top.ApplyTheme(Theme("clay.dark"));
                Assert.NotSame(first, split.DropDown);
                Assert.True(first.IsDisposed);
                Assert.Equal(Theme("clay.dark").Page.Popover, split.DropDown.BackColor);
                ToolStripDropDown second = split.DropDown;
                top.ApplyDpi(144);
                Assert.NotSame(second, split.DropDown);
                Assert.True(second.IsDisposed);
                Assert.Single(split.DropDownItems);
            }
            var icons = new WindowPage("rebarx.drawing", "Drawing", export: new PageAction("rebarx.export-pdf", "Export PDF", null,
                new ButtonAction(() => { }), new[] { new PageAction("rebarx.export-cad", "Export CAD", "rotate-cw", new ButtonAction(() => { })) }));
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, Content(icons)))
            {
                var split = (ExportSplit)Top(view).A2End.Items[WindowButtons.ShareId];
                Assert.True(((ToolStripDropDownMenu)split.DropDown).ShowImageMargin);
            }
        }

        // The split's menu is the row's own: WinForms does not free a drop-down assigned to an item, so the row frees it.
        [Fact]
        public void The_row_frees_the_split_s_menu_with_itself()
        {
            ToolStripDropDown menu;
            using (var top = new TopRow(Light, new ButtonPart("A1", id => null), new DrawnFrameTests.FakeApi()))
            {
                top.PutPageButtons(new ButtonPart("A2", id => null));
                menu = ((ExportSplit)top.A2End.Items[WindowButtons.ShareId]).DropDown;
                Assert.False(menu.IsDisposed);
            }
            Assert.True(menu.IsDisposed);
        }

        [Fact]
        public void Only_the_page_that_sets_an_export_draws_A2_3()
        {
            var drawing = new WindowPage("rebarx.drawing", "Drawing", export: ExportOf(() => { }, () => { }));
            var inputs = new WindowPage("rebarx.inputs", "Inputs");
            var content = new WindowContent(new[] { new PageGroup("rebarx", "RebarX", PageGroupKind.Module,
                new[] { new PageElement("rebarx.piles", "Piles", new[] { drawing, inputs }) }) });
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, content))
            {
                TopRow top = Top(view);
                Assert.True(top.A2End.Items[WindowButtons.ShareId].Available);
                Choose(view, "rebarx.inputs");
                Assert.False(top.A2End.Items[WindowButtons.ShareId].Available);
                Assert.True((top.A2End.Items[WindowButtons.ShareId].AccessibilityObject.GetChild(0).State & AccessibleStates.Invisible) != 0);
                Assert.Empty(((ExportSplit)top.A2End.Items[WindowButtons.ShareId]).DropDownItems);
                Choose(view, "rebarx.drawing");
                Assert.True(top.A2End.Items[WindowButtons.ShareId].Available);
                Assert.Single(((ExportSplit)top.A2End.Items[WindowButtons.ShareId]).DropDownItems);
            }
        }

        // A page picked in B1b, as a user picks it.
        private static void Choose(WindowView view, string pageId)
        {
            PageTree tree = All(view.Root).OfType<PageTree>().Single();
            IntPtr unused = tree.Handle;
            tree.SelectedNode = tree.Find(pageId);
            Assert.Equal(pageId, view.OpenPageId);
        }

        private static IEnumerable<Control> All(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control inner in All(child)) yield return inner;
            }
        }

        // A key as the strip hands it to its selected item (ToolStripItem.ProcessDialogKey), as a key press on the focused
        // strip does.
        private static bool DialogKey(ToolStripItem item, Keys key) =>
            (bool)typeof(ToolStripItem).GetMethod("ProcessDialogKey", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(item, new object[] { key });

        private static WindowContent Content(WindowPage page) => new WindowContent(
            new[] { new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { new PageElement("rebarx.piles", "Piles", new[] { page }) }) });

        private static readonly mbi.platform.hosting.ShellViewInfo Info = new mbi.platform.hosting.ShellViewInfo("RebarX", null, "Book1");

        private static WindowView OpenView(TestWindow window, int width, WindowContent content) => OpenView(window, width, content, Info);

        private static WindowView OpenView(TestWindow window, int width, WindowContent content, mbi.platform.hosting.ShellViewInfo info)
        {
            var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi());
            IntPtr unused = window.Handle;
            window.SetContent(view.Root);
            view.Show(content, new Bodies(content), info);
            window.ClientSize = new Size(width, 600);
            return view;
        }

        // The middle of a strip's item, on the screen, checked to lie in the row, outside the caption buttons, on the item: so
        // only the hit test's item check can make it the client's (#1020's gate, tests SHOULD-2).
        private static Point OnItem(TopRow top, ToolStrip strip, string name)
        {
            ToolStripItem item = strip.Items[name];
            Assert.True(item.Available, name);
            Assert.False(item.Bounds.IsEmpty, name + " has no bounds");
            Assert.True(strip.Visible && !strip.Bounds.IsEmpty, strip.Name + " is not laid out: " + strip.Bounds);
            var inRow = new Point(strip.Left + item.Bounds.Left + item.Width / 2, strip.Top + item.Bounds.Top + item.Height / 2);
            Assert.True(top.ClientRectangle.Contains(inRow), name + " at " + inRow + " is outside the row " + top.ClientRectangle);
            Assert.True(strip.Bounds.Contains(inRow), name + " at " + inRow + " is outside its strip " + strip.Bounds);
            Assert.Same(item, strip.GetItemAt(new Point(inRow.X - strip.Left, inRow.Y - strip.Top)));
            Point screen = top.PointToScreen(inRow);
            Assert.Equal(inRow, top.PointToClient(screen));
            foreach (Control caption in top.Controls)
                if (!(caption is ToolStrip)) Assert.False(caption.Bounds.Contains(inRow), name + " lies on " + caption.GetType().Name);
            return screen;
        }

        private static TopRow Top(WindowView view) => view.Root.Controls.OfType<TopRow>().Single();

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

        private sealed class Bodies : mbi.platform.hosting.IShellContent
        {
            public Bodies(WindowContent content)
            {
                Content = content;
            }

            public WindowContent Content { get; }

            public Control CreateTabBody(string tabId) => null;

            public Control CreatePageBody(string pageId) => null;

            public System.Threading.Tasks.Task<mbi.platform.validation.FindingSet> ValidateAsync(mbi.platform.editing.WorkbookSnapshot snapshot,
                System.Threading.CancellationToken cancellation) => System.Threading.Tasks.Task.FromResult(mbi.platform.validation.FindingSet.Empty);

            public void Dispose()
            {
            }
        }

        private static double Ratio(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        private static double Luminance(Color c) => 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);

        private static double Channel(int v)
        {
            double s = v / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
    }
}
