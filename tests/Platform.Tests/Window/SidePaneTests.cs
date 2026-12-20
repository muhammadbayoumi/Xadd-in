using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// D, the side pane, and D5, the Activity panel (W-S6 part 4, #900): D1 in the pane above D2 on either side (the
    /// owner's «الخيار 1 (موصى به)»), D1.end's toggles at the top row's end, the menus G5 and G6, and the colours each state
    /// draws in. No window is shown.
    /// </summary>
    public class SidePaneTests
    {
        public static readonly TheoryData<string> Packs = new TheoryData<string> { "clay.light", "clay.dark" };

        private static WindowTheme Theme(string pack) =>
            WindowTheme.From(pack == "clay.dark" ? PackRegistry.ClayDark : PackRegistry.ClayLight);

        private static WindowTheme Dark => Theme("clay.dark");

        [Fact]
        public void D5_drawn_again_at_the_same_size_still_paints_its_heading()
        {
            // WinForms' Control.Font keeps its font when given an equal one; D5 used to dispose that font at its second
            // draw, and the heading then threw "Parameter is not valid" when it painted (#900, the Activity capture).
            using (var view = new ActivityView(Dark) { Size = new Size(320, 400) })
            {
                IntPtr unused = view.Handle;
                view.ApplyTheme(Dark);
                view.ApplyTheme(Dark);
                Font font = view.Controls["D5.heading"].Font;
                Assert.True(font.Bold);
                // GDI+ refuses a disposed font: GetHeight throws where the heading's paint would.
                Assert.True(font.GetHeight() > 0);
            }
        }

        [Fact]
        public void BoldFont_keeps_the_held_copy_when_the_new_one_is_equal_and_swaps_it_when_it_is_not()
        {
            using (var label = new Label())
            using (var regular = new Font("Segoe UI", 9f))
            using (var larger = new Font("Segoe UI", 12f))
            {
                Font first = BoldFont.Swap(null, regular, f => label.Font = f);
                Font again = BoldFont.Swap(first, regular, f => label.Font = f);
                Assert.Same(first, again);
                Assert.Same(first, label.Font);
                Assert.True(label.Font.GetHeight() > 0);

                Font next = BoldFont.Swap(again, larger, f => label.Font = f);
                Assert.NotSame(first, next);
                Assert.Same(next, label.Font);
                Assert.Equal(12f, next.Size);
                next.Dispose();
            }
        }

        private static SideTab[] RebarXTabs() => new[]
        {
            new SideTab("rebarx.issues", "Issues", new[]
            {
                new PageAction("rebarx.issues.refresh", "Check again", null, new ButtonAction(() => { })),
                new PageAction("rebarx.issues.go-to", "Go to the cell", null, new ButtonAction(() => { }, emphasis: ButtonEmphasis.Primary)),
            }),
            new SideTab("rebarx.details", "Details"),
            new SideTab("rebarx.help", "Help"),
            new SideTab("rebarx.drawing", "Drawing", inactive: InactiveReason.NotDecided),
        };

        private static ButtonPart D1(List<string> pressed) => new ButtonPart("D1", id =>
            id == "d1.open-tab" || id == "d1.move" || id == "d1.side-pane-toggle" ? new ButtonAction(() => pressed.Add(id)) : null);

        private static SidePaneView Pane(List<string> pressed, string open = "rebarx.issues", List<string> picked = null)
        {
            var pane = new SidePaneView(Dark) { Width = 320, Height = 600 };
            ButtonPart d1 = D1(pressed);
            pane.PutButtons(d1["d1.open-tab"], d1["d1.move"]);
            SideTab[] tabs = RebarXTabs();
            pane.ShowTabs(tabs, open, id => picked?.Add(id));
            pane.Show(tabs.Single(t => t.Id == open), new ButtonPart("D2", id => null)["d2.title"], null);
            pane.PerformLayout();
            return pane;
        }

        // D1 above D2 above D3, in the pane: D1 takes the pane's whole width on either side (the owner's choice 1, #900).
        [Fact]
        public void D1_lies_in_the_pane_above_D2_and_D3_fills_the_rest()
        {
            using (SidePaneView pane = Pane(new List<string>()))
            {
                Control d1 = pane.Controls["D1"], d2 = pane.Controls["D2"], d3 = pane.Controls["D3"];
                Assert.Same(pane.Tabs, d1);
                Assert.Equal(0, d1.Top);
                Assert.Equal(d1.Bottom, d2.Top);
                Assert.Equal(d2.Bottom, d3.Top);
                Assert.Equal(pane.ClientSize.Width, d1.Width);
                Assert.Equal(44, d1.Height);
                Assert.Equal(44, d2.Height);
                Assert.Equal(pane.ClientSize.Height - 88, d3.Height);
            }
        }

        [Fact]
        public void D1_holds_the_active_tabs_the_open_one_raised_then_Open_a_tab_and_Move()
        {
            using (SidePaneView pane = Pane(new List<string>()))
            {
                ToolStripItem[] items = pane.Tabs.Items.Cast<ToolStripItem>().ToArray();
                Assert.Equal(new[] { "rebarx.issues", "rebarx.details", "rebarx.help", "d1.open-tab", "d1.move" }, items.Select(i => i.Name).ToArray());
                var open = (ToolStripButton)items[0];
                Assert.True(open.Checked);
                Assert.Equal(AccessibleRole.PageTab, open.AccessibleRole);
                Assert.Equal(ToolStripItemOverflow.Never, open.Overflow);
                Assert.False(((ToolStripButton)items[1]).Checked);
                Assert.Equal(ToolStripItemOverflow.AsNeeded, items[1].Overflow);
                // + and Move never go under the overflow; Drawing, whose use is not decided, waits in G5.
                Assert.Equal(ToolStripItemOverflow.Never, items[3].Overflow);
                Assert.Equal(ToolStripItemOverflow.Never, items[4].Overflow);
                Assert.True(pane.Tabs.CanOverflow);
            }
        }

        // Each control's route (#900 stage 7): a tab picks itself, + opens G5, ⤢ opens G6.
        [Fact]
        public void A_tab_picks_itself_and_D1_s_buttons_press_their_places()
        {
            var pressed = new List<string>();
            var picked = new List<string>();
            using (SidePaneView pane = Pane(pressed, picked: picked))
            {
                pane.Tabs.Items["rebarx.help"].PerformClick();
                pane.Tabs.Items["d1.open-tab"].PerformClick();
                pane.Tabs.Items["d1.move"].PerformClick();

                Assert.Equal(new[] { "rebarx.help" }, picked);
                Assert.Equal(new[] { "d1.open-tab", "d1.move" }, pressed);
                Assert.Equal("Open a tab", pane.Tabs.Items["d1.open-tab"].AccessibleName);
                Assert.Equal("Move to", pane.Tabs.Items["d1.move"].AccessibleName);
            }
        }

        [Fact]
        public void D2_shows_the_tab_s_title_and_its_main_button_which_runs_its_action()
        {
            int ran = 0;
            var tab = new SideTab("rebarx.issues", "Issues", new[]
            {
                new PageAction("rebarx.issues.go-to", "Go to the cell", null, new ButtonAction(() => ran++, emphasis: ButtonEmphasis.Primary)),
            });
            using (var pane = new SidePaneView(Dark) { Width = 320, Height = 600 })
            {
                pane.Show(tab, new ButtonPart("D2", id => null)["d2.title"], null);
                var header = (ToolStrip)pane.Controls["D2"];
                Assert.Equal("Issues", header.Items["d2.title-text"].Text);
                ToolStripItem main = header.Items["d2.main"];
                Assert.True(main.Available);
                Assert.Equal("Go to the cell", main.Text);

                main.PerformClick();

                Assert.Equal(1, ran);
                pane.Show(new SideTab("rebarx.help", "Help"), new ButtonPart("D2", id => null)["d2.title"], null);
                Assert.False(header.Items["d2.main"].Available);
            }
        }

        [Fact]
        public void D1_s_overflow_draws_its_own_sign_and_lists_in_C_s_menu_look()
        {
            using (SidePaneView pane = Pane(new List<string>()))
            {
                Assert.Equal("More tabs", pane.Tabs.OverflowButton.AccessibleName);
                Assert.IsType<WindowRenderer>(pane.Tabs.OverflowButton.DropDown.Renderer);
                Assert.True(LucideIcons.Has("chevrons-right"));
            }
        }

        // D1.end at the top row's end, before A3: A2.4 and D1.5, checked while their panel is open (#900 stage 5, should 3).
        [Fact]
        public void D1_end_holds_the_Activity_and_pane_toggles_checked_while_their_panel_is_open()
        {
            var pressed = new List<string>();
            var a2 = new ButtonPart("A2", id => id == "a2.activity-toggle" ? new ButtonAction(() => pressed.Add(id)) : null);
            using (var row = new TopRow(Dark, new ButtonPart("A1", id => null), new DrawnFrameTests.FakeApi()))
            {
                row.PutPanelToggles(a2["a2.activity-toggle"], D1(pressed)["d1.side-pane-toggle"]);
                row.Width = 1000;
                row.PerformLayout();
                var activity = (ToolStripButton)row.End.Items["a2.activity-toggle"];
                var toggle = (ToolStripButton)row.End.Items["d1.side-pane-toggle"];

                Assert.Equal(row.Caption.Left, row.End.Right);
                Assert.False(activity.Checked);
                Assert.False(toggle.Checked);
                Assert.Equal(AccessibleRole.CheckButton, toggle.AccessibleRole);
                Assert.Equal("Show side pane", toggle.AccessibleName);

                row.SetPanels(paneOpen: true, activityOpen: false);
                Assert.True(toggle.Checked);
                Assert.Equal("Hide side pane", toggle.AccessibleName);
                row.SetPanels(paneOpen: false, activityOpen: true);
                Assert.False(toggle.Checked);
                Assert.True(activity.Checked);
                Assert.Equal("Hide activity", activity.AccessibleName);

                activity.PerformClick();
                toggle.PerformClick();
                Assert.Equal(new[] { "a2.activity-toggle", "d1.side-pane-toggle" }, pressed);
            }
        }

        // G5: the product's tabs, the open one checked, Drawing inactive with its reason; then the window's own kinds, which
        // wait (the coordinator's ruling, #306 -7862747270).
        [Fact]
        public void G5_lists_the_product_s_tabs_then_the_window_s_own_kinds_which_wait()
        {
            var images = new List<Image>();
            var opened = new List<string>();
            var g5 = new ButtonPart("G5", id => null);
            using (ContextMenuStrip menu = PaneMenus.TabKinds(RebarXTabs(), "rebarx.issues", g5, opened.Add, Dark, 96, images))
            {
                var tabs = menu.Items.OfType<ToolStripMenuItem>().Take(4).ToArray();
                Assert.Equal(new[] { "rebarx.issues", "rebarx.details", "rebarx.help", "rebarx.drawing" }, tabs.Select(i => i.Name).ToArray());
                Assert.True(tabs[0].Checked);
                Assert.False(tabs[1].Checked);
                Assert.False(tabs[3].Enabled);
                Assert.Equal(WindowWords.NotDecided, tabs[3].AccessibleDescription);
                Assert.IsType<ToolStripSeparator>(menu.Items[4]);
                var kinds = menu.Items.OfType<ToolStripMenuItem>().Skip(4).ToArray();
                Assert.Equal(new[] { "g5.changes", "g5.browser", "g5.files", "g5.terminal", "g5.side-chat", "g5.artifacts" }, kinds.Select(i => i.Name).ToArray());
                Assert.All(kinds, k => Assert.False(k.Enabled));

                tabs[2].PerformClick();
                Assert.Equal(new[] { "rebarx.help" }, opened);
                Assert.True(menu.ShowCheckMargin);
            }
            foreach (Image i in images) i.Dispose();
        }

        // G6: Left and Right act, a radio bullet marking the pane's side (#900 stage 5, could 8); Top and Bottom wait (G6.1
        // «يمين ويسار»); Expand acts, checked while expanded, with Ctrl+Shift+\; Move to new window waits (G6.3).
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void G6_marks_the_pane_s_side_with_a_bullet_and_checks_Expand_while_expanded(bool left, bool expanded)
        {
            var images = new List<Image>();
            var pressed = new List<string>();
            var g6 = new ButtonPart("G6", id =>
                id == "g6.left" || id == "g6.right" || id == "g6.expand" ? new ButtonAction(() => pressed.Add(id)) : null);
            using (ContextMenuStrip menu = PaneMenus.MoveTo(g6, left, expanded, Dark, 96, images))
            {
                Func<string, ToolStripMenuItem> item = id => (ToolStripMenuItem)menu.Items[id];
                Assert.Equal("Move to", menu.Items["g6.heading"].Text);
                foreach (string id in new[] { "g6.left", "g6.right", "g6.top", "g6.bottom" })
                    Assert.Equal(AccessibleRole.RadioButton, item(id).AccessibleRole);
                Assert.Equal(left, item("g6.left").Checked);
                Assert.Equal(!left, item("g6.right").Checked);
                Assert.True(item("g6.left").Enabled && item("g6.right").Enabled);
                Assert.False(item("g6.top").Enabled || item("g6.bottom").Enabled || item("g6.new-window").Enabled);
                Assert.Equal(expanded, item("g6.expand").Checked);
                Assert.Equal(expanded ? "Restore" : "Expand", item("g6.expand").Text);
                Assert.Equal("Ctrl+Shift+\\", item("g6.expand").ShortcutKeyDisplayString);
                Assert.NotEqual(AccessibleRole.RadioButton, item("g6.expand").AccessibleRole);

                item("g6.left").PerformClick();
                item("g6.expand").PerformClick();
                Assert.Equal(new[] { "g6.left", "g6.expand" }, pressed);
            }
            foreach (Image i in images) i.Dispose();
        }

        [Fact]
        public void A_running_row_says_its_share_and_an_ended_one_how_it_ended()
        {
            var runs = new ActivityList();
            var running = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((token, progress) => { progress.Report(0.4); return new System.Threading.Tasks.TaskCompletionSource<bool>().Task; }));
            running.Press();
            var quiet = new ButtonSlot(ButtonScope.PerProduct, "rebarx.check", null,
                new ButtonAction((token, progress) => new System.Threading.Tasks.TaskCompletionSource<bool>().Task));
            quiet.Press();
            var done = new ButtonSlot(ButtonScope.PerProduct, "rebarx.done", null,
                new ButtonAction((token, progress) => System.Threading.Tasks.Task.FromResult(true)));
            done.Press();

            ActivityRun a = runs.Hold("Write schedule", running.Running);
            ActivityRun b = runs.Hold("Check", quiet.Running);
            ActivityRun c = runs.Hold("Done", done.Running);
            runs.Refresh();

            Assert.Equal("Running · 40 %", ActivityView.Words(a));
            Assert.Equal("Running", ActivityView.Words(b));
            Assert.Equal("Done", ActivityView.Words(c));
            runs.CancelAll();
        }

        // The colours each part-4 state draws in, in Clay light and Clay dark: words at 4.5:1 (WCAG 2.2, 1.4.3) and icons
        // and the radio bullet at 3:1 (1.4.11), over the fill they sit on.
        [Theory]
        [MemberData(nameof(Packs))]
        public void Every_state_s_words_and_marks_clear_their_contrast(string pack)
        {
            WindowTheme t = Theme(pack);
            // D1's open tab and an open panel's toggle: the pressed fill, held.
            Assert.True(Ratio(t.Foreground, t.Pressed) >= 4.5, "open tab words on the pressed fill");
            Assert.True(Ratio(t.IconForeground, t.Pressed) >= 3, "a checked toggle's icon on the pressed fill");
            // D1, D2 and D5 at rest, and under the pointer.
            Assert.True(Ratio(t.Foreground, t.Background) >= 4.5, "tab words and D2's title");
            Assert.True(Ratio(t.HoverForeground, t.Hover) >= 4.5, "a hovered tab's words");
            Assert.True(Ratio(t.IconForeground, t.Background) >= 3, "D1's and D5's icons, the overflow chevrons");
            Assert.True(Ratio(t.IconHover, t.Hover) >= 3, "a hovered icon");
            Assert.True(Ratio(t.MutedForeground, t.Background) >= 4.5, "a run's state words");
            // G5 and G6 on the popover: the words, the heading, the check and the radio bullet, at rest and hovered.
            Assert.True(Ratio(t.Foreground, t.Page.Popover) >= 4.5, "a menu item's words");
            Assert.True(Ratio(t.MutedForeground, t.Page.Popover) >= 4.5, "G6's heading");
            Assert.True(Ratio(t.HoverForeground, t.Hover) >= 4.5, "a hovered menu item's words, check and bullet");
            Assert.True(Ratio(t.Foreground, t.Page.Popover) >= 3, "the check and the radio bullet");
        }

        // The window's routes (#900 stage 7), on a window that is never shown: D1.5, A2.4, G5, G6 and Ctrl+Shift+\.
        [Fact]
        public void D1_5_opens_the_pane_on_the_page_s_tab_and_closes_it()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100))
            {
                ToolStripItem toggle = Top(view).End.Items["d1.side-pane-toggle"];
                Assert.False(view.WidthRoot.SidePaneOpen);

                toggle.PerformClick();

                Assert.True(view.WidthRoot.SidePaneOpen);
                Assert.Equal(320, view.WidthRoot.SidePane.Width);
                Assert.True(((ToolStripButton)view.SidePane.Tabs.Items["rebarx.issues"]).Checked);
                Assert.Equal("Issues", view.SidePane.Header.Items["d2.title-text"].Text);
                Assert.True(((ToolStripButton)toggle).Checked);

                toggle.PerformClick();
                Assert.False(view.WidthRoot.SidePaneOpen);
                Assert.False(((ToolStripButton)toggle).Checked);
            }
        }

        [Fact]
        public void A2_4_opens_D5_in_the_pane_s_place_and_closes_it()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100))
            {
                view.OpenTab("rebarx.issues");
                ToolStripItem activity = Top(view).End.Items["a2.activity-toggle"];

                activity.PerformClick();

                Assert.True(view.WidthRoot.ActivityPanelOpen);
                Assert.False(view.WidthRoot.SidePaneOpen);
                Assert.True(((ToolStripButton)activity).Checked);
                activity.PerformClick();
                Assert.False(view.WidthRoot.ActivityPanelOpen);
            }
        }

        [Fact]
        public void G6_puts_the_pane_left_and_back_and_Expand_hides_the_page_until_restored()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100))
            {
                view.OpenTab("rebarx.issues");
                int page = view.WidthRoot.PageColumn.Width, pane = view.WidthRoot.SidePane.Width;
                Press(view.ShowMenu("d1.move"), "g6.left");

                Assert.True(view.WidthRoot.PaneOnLeft);
                Assert.True(view.WidthRoot.SidePane.Left < view.WidthRoot.PageColumn.Left);
                Assert.Equal(pane, view.WidthRoot.SidePane.Width);

                Press(view.ShowMenu("d1.move"), "g6.right");
                Assert.False(view.WidthRoot.PaneOnLeft);
                Assert.True(view.WidthRoot.SidePane.Left > view.WidthRoot.PageColumn.Left);

                Press(view.ShowMenu("d1.move"), "g6.expand");
                Assert.True(view.WidthRoot.Expanded);
                // The window is never shown, so Visible reads false throughout: the page's width says it is gone.
                Assert.Equal(0, view.WidthRoot.PageColumn.Width);
                Assert.Equal(view.WidthRoot.ClientSize.Width - view.WidthRoot.Sidebar.Width, view.WidthRoot.SidePane.Width);
                Assert.True(((ToolStripMenuItem)view.ShowMenu("d1.move").Items["g6.expand"]).Checked);

                // Ctrl+Shift+\ restores the three parts at the widths the user had.
                Assert.True(((WindowRoot)view.Root).Key(Keys.Control | Keys.Shift | Keys.OemBackslash));
                Assert.False(view.WidthRoot.Expanded);
                Assert.Equal(page, view.WidthRoot.PageColumn.Width);
                Assert.Equal(pane, view.WidthRoot.SidePane.Width);

                // With the pane closed, the shortcut is not the window's.
                Top(view).End.Items["d1.side-pane-toggle"].PerformClick();
                Assert.False(((WindowRoot)view.Root).Key(Keys.Control | Keys.Shift | Keys.OemBackslash));
            }
        }

        [Fact]
        public void G5_opens_the_tab_it_names()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100))
            {
                view.OpenTab("rebarx.issues");
                Press(view.ShowMenu("d1.open-tab"), "rebarx.help");

                Assert.True(((ToolStripButton)view.SidePane.Tabs.Items["rebarx.help"]).Checked);
                Assert.False(((ToolStripButton)view.SidePane.Tabs.Items["rebarx.issues"]).Checked);
                Assert.Equal("Help", view.SidePane.Header.Items["d2.title-text"].Text);
                // An inactive tab opens nothing.
                view.OpenTab("rebarx.drawing");
                Assert.Equal("Help", view.SidePane.Header.Items["d2.title-text"].Text);
            }
        }

        // A redraw whose content still holds the open tab shows D2 again from the new content: its title, and a main button
        // that presses the new action (#982's gate, quality SHOULD-1).
        [Fact]
        public void A_redraw_shows_the_open_tab_s_new_title_and_main_action_in_D2()
        {
            var bodies = new Bodies();
            var pressed = new List<string>();
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, bodies))
            {
                view.OpenTab("rebarx.issues");
                Assert.Equal("Issues", view.SidePane.Header.Items["d2.title-text"].Text);
                Control d3 = view.SidePane.Controls.Find("D3", true).Single();
                Control body = d3.Controls.Cast<Control>().Single();
                int removed = 0;
                d3.ControlRemoved += (s, e) => removed++;

                bodies.Drawn = Content(new[]
                {
                    new SideTab("rebarx.issues", "Problems", new[]
                    {
                        new PageAction("rebarx.issues.fix", "Fix all", null, new ButtonAction(() => pressed.Add("fix"), emphasis: ButtonEmphasis.Primary)),
                    }),
                    new SideTab("rebarx.details", "Details"),
                });
                view.Redraw(Info);

                Assert.Equal("Problems", view.SidePane.Header.Items["d2.title-text"].Text);
                ToolStripItem main = view.SidePane.Header.Items["d2.main"];
                Assert.Equal("Fix all", main.Text);
                main.PerformClick();
                Assert.Equal(new[] { "fix" }, pressed);
                // The tab's body stays in D3, never taken out and put back, so it keeps the focus (architecture r2).
                Assert.Same(body, d3.Controls.Cast<Control>().Single());
                Assert.Equal(0, removed);
            }
        }

        // A redraw reads the runs again, as ActivityList's contract says, so D5 shows a run that has ended (#982's gate,
        // quality SHOULD-4).
        [Fact]
        public void A_redraw_reads_the_runs_again_and_D5_shows_an_ended_run()
        {
            var tcs = new System.Threading.Tasks.TaskCompletionSource<bool>();
            var slot = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((token, progress) => tcs.Task));
            Assert.True(slot.Press());
            var runs = new ActivityList();
            runs.Hold("Write schedule", slot.Running);
            var bodies = new Bodies { Drawn = Content(RebarXTabs()) };
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, bodies))
            {
                view.ShowRuns(runs);
                Control rows = view.WidthRoot.ActivityPanel.Controls.OfType<ActivityView>().Single().Controls["D5.rows"];
                Assert.Contains("Running", WordsIn(rows));

                tcs.SetResult(true);
                view.Redraw(Info);

                Assert.Contains("Done", WordsIn(rows));
                Assert.DoesNotContain("Running", WordsIn(rows));
            }
        }

        // Two runs for D5: "Write schedule" running, whose work ends cancelled when its token is, held after "Done", which
        // ended and made something to open.
        private sealed class TwoRuns
        {
            public readonly ActivityList Runs = new ActivityList();
            public readonly ButtonRun Running;
            public int Opened;

            public TwoRuns()
            {
                var done = new ButtonSlot(ButtonScope.PerProduct, "rebarx.done", null,
                    new ButtonAction((token, progress) => System.Threading.Tasks.Task.FromResult(true)));
                Assert.True(done.Press());
                ActivityRun ended = Runs.Hold("Done", done.Running);
                ended.Made = new PageAction("rebarx.open-schedule", "Open the schedule", null, new ButtonAction(() => Opened++));

                var running = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                    new ButtonAction((token, progress) =>
                    {
                        var tcs = new System.Threading.Tasks.TaskCompletionSource<bool>();
                        token.Register(() => tcs.TrySetCanceled());
                        return tcs.Task;
                    }));
                Assert.True(running.Press());
                Running = running.Running;
                Runs.Hold("Write schedule", Running);
            }
        }

        private static Control[] Rows(ActivityView view) =>
            view.Controls["D5.rows"].Controls.Cast<Control>().OrderBy(r => r.Top).ToArray();

        private static Button ButtonIn(Control row, string words) =>
            row.Controls.OfType<Button>().SingleOrDefault(b => b.AccessibleName == words);

        // D5 shown (MUST-1 of #982's tests gate): the rows are laid out at the panel's width, drawn again when that width
        // changes (#900 stage 4: drawn while D5 was closed they were 0 wide), the newest first, Cancel on the running row
        // (D5.2) and Open on the ended one that made something (D5.3). A view never shown, so the screen caps nothing.
        [Fact]
        public void D5_lays_its_rows_out_at_its_width_newest_first_with_Cancel_and_Open()
        {
            var two = new TwoRuns();
            using (var view = new ActivityView(Dark) { Size = new Size(0, 400) })
            {
                view.Show(two.Runs.Runs);
                Control rows = view.Controls["D5.rows"];
                Assert.All(Rows(view), r => Assert.Equal(0, r.Width));

                view.Width = 320;
                view.PerformLayout();

                Control[] drawn = Rows(view);
                Assert.Equal(2, drawn.Length);
                Assert.True(rows.ClientSize.Width > 0);
                Assert.All(drawn, r => Assert.Equal(rows.ClientSize.Width, r.Width));
                // The words were laid out at the new width too, not only stretched rows (anchors stretch a row, not its words).
                Assert.All(drawn, r => Assert.All(r.Controls.OfType<Label>(), l => Assert.True(l.Width > 0, "a run's words are wider than 0")));
                Assert.Equal(new[] { "Write schedule", "Done" }, drawn.Select(r => r.AccessibleName).ToArray());

                Button cancel = ButtonIn(drawn[0], "Cancel");
                Assert.NotNull(cancel);
                Assert.Null(ButtonIn(drawn[1], "Cancel"));
                Button open = ButtonIn(drawn[1], "Open the schedule");
                Assert.NotNull(open);
                Assert.True(open.Right <= drawn[1].Width && open.Left > 0, "Open lies inside its row");

                open.PerformClick();
                Assert.Equal(1, two.Opened);
                cancel.PerformClick();
                Assert.True(two.Running.Task.IsCanceled);
            }
        }

        // D5 in its place in the width root (MUST-1): runs shown while the panel is closed are laid out at its width once
        // it opens. The root is never parented to a window, so the CI runner's 1,024-pixel screen does not cap it under
        // ActivityPanelShownFrom.
        [Fact]
        public void D5_opened_in_the_width_root_shows_its_runs_at_the_panel_s_width()
        {
            var two = new TwoRuns();
            using (var root = new WidthRoot(Dark, new Panel(), new StatusLine(Dark)))
            {
                var view = new ActivityView(Dark) { Dock = DockStyle.Fill };
                root.ActivityPanel.Controls.Add(view);
                root.Size = new Size(WindowSizes.ActivityPanelShownFrom + 60, 600);
                root.PerformLayout();
                view.Show(two.Runs.Runs);

                root.Change(s => s.OpenActivityPanel());

                Assert.True(root.ActivityPanel.Visible);
                Control rows = view.Controls["D5.rows"];
                Control[] drawn = Rows(view);
                Assert.Equal(2, drawn.Length);
                Assert.True(rows.ClientSize.Width > 0);
                Assert.All(drawn, r => Assert.Equal(rows.ClientSize.Width, r.Width));
                Assert.Equal("Write schedule", drawn[0].AccessibleName);
                two.Runs.CancelAll();
            }
        }

        // Expand hides the page's column, and Restore shows it again (G6.2; SHOULD-4 of #982's tests gate), on a root never
        // parented to a window, so Visible reads what the root set.
        [Fact]
        public void Expand_hides_the_page_s_column_and_Restore_shows_it()
        {
            using (var root = new WidthRoot(Dark, new Panel(), new StatusLine(Dark)))
            {
                root.Size = new Size(1100, 600);
                root.PerformLayout();
                root.Change(s => s.OpenSidePane());
                Assert.True(root.PageColumn.Visible);

                root.Change(s => s.ToggleExpand());
                Assert.False(root.PageColumn.Visible);
                Assert.True(root.SidePane.Visible);

                root.Change(s => s.ToggleExpand());
                Assert.True(root.PageColumn.Visible);
            }
        }

        // Ctrl+Shift+\ from either key: VK_OEM_5 (Keys.OemPipe) on a US layout, VK_OEM_102 (Keys.OemBackslash) on ISO's extra
        // key (SHOULD-1 of #982's tests gate).
        [Theory]
        [InlineData(Keys.OemPipe)]
        [InlineData(Keys.OemBackslash)]
        public void Ctrl_Shift_backslash_expands_and_restores_from_either_key(Keys key)
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100))
            {
                view.OpenTab("rebarx.issues");
                var root = (WindowRoot)view.Root;

                Assert.True(root.Key(Keys.Control | Keys.Shift | key));
                Assert.True(view.WidthRoot.Expanded);
                Assert.True(root.Key(Keys.Control | Keys.Shift | key));
                Assert.False(view.WidthRoot.Expanded);
            }
        }

        // D1.5 reopens the pane on the tab last open, not the page's (SHOULD-2 of #982's tests gate).
        [Fact]
        public void D1_5_reopens_the_pane_on_the_tab_last_open()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100))
            {
                ToolStripItem toggle = Top(view).End.Items["d1.side-pane-toggle"];
                view.OpenTab("rebarx.help");
                toggle.PerformClick();
                Assert.False(view.WidthRoot.SidePaneOpen);

                toggle.PerformClick();

                Assert.True(view.WidthRoot.SidePaneOpen);
                Assert.True(((ToolStripButton)view.SidePane.Tabs.Items["rebarx.help"]).Checked);
                Assert.Equal("Help", view.SidePane.Header.Items["d2.title-text"].Text);
            }
        }

        // D1.5 on a fresh view opens the page's own tab where it is not the first (SHOULD-2).
        [Fact]
        public void D1_5_first_opens_the_page_s_own_tab_not_the_first()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, content: Content(RebarXTabs(), opensWithTab: "rebarx.details")))
            {
                Top(view).End.Items["d1.side-pane-toggle"].PerformClick();

                Assert.True(view.WidthRoot.SidePaneOpen);
                Assert.True(((ToolStripButton)view.SidePane.Tabs.Items["rebarx.details"]).Checked);
                Assert.False(((ToolStripButton)view.SidePane.Tabs.Items["rebarx.issues"]).Checked);
                Assert.Equal("Details", view.SidePane.Header.Items["d2.title-text"].Text);
            }
        }

        // A redraw whose content no longer holds the open tab, or holds it inactive, closes the pane and empties D2; a gone
        // tab's body is disposed (SHOULD-3 of #982's tests gate).
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_redraw_without_the_open_tab_closes_the_pane(bool gone)
        {
            var bodies = new Bodies();
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1100, bodies))
            {
                view.OpenTab("rebarx.help");
                Assert.True(view.WidthRoot.SidePaneOpen);
                Control help = bodies.Made["rebarx.help"];

                var tabs = new List<SideTab> { new SideTab("rebarx.issues", "Issues"), new SideTab("rebarx.details", "Details") };
                if (!gone) tabs.Add(new SideTab("rebarx.help", "Help", inactive: InactiveReason.NotDecided));
                bodies.Drawn = Content(tabs.ToArray());
                view.Redraw(Info);

                Assert.False(view.WidthRoot.SidePaneOpen);
                Assert.Equal("", view.SidePane.Header.Items["d2.title-text"].Text);
                Assert.Equal(gone, help.IsDisposed);
            }
        }

        private static List<string> WordsIn(Control parent)
        {
            var words = new List<string>();
            foreach (Control child in parent.Controls)
            {
                if (child is Label) words.Add(child.Text);
                words.AddRange(WordsIn(child));
            }
            return words;
        }

        private static void Press(ContextMenuStrip menu, string id)
        {
            menu.Items[id].PerformClick();
            menu.Dispose();
        }

        private static WindowContent Content(SideTab[] tabs, string opensWithTab = "rebarx.issues")
        {
            var page = new WindowPage("rebarx.schedule", "Bar schedule", opensWithTab: opensWithTab);
            return new WindowContent(
                new[] { new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { new PageElement("rebarx.piles", "Piles", new[] { page }) }) },
                tabs);
        }

        private static readonly mbi.platform.hosting.ShellViewInfo Info = new mbi.platform.hosting.ShellViewInfo("RebarX", null, "Book1");

        private static WindowView OpenView(TestWindow window, int width, Bodies bodies = null, WindowContent content = null)
        {
            var view = new WindowView(window, Dark, new DrawnFrameTests.FakeApi());
            IntPtr unused = window.Handle;
            window.SetContent(view.Root);
            view.Show(content ?? Content(RebarXTabs()), bodies ?? new Bodies(), Info);
            window.ClientSize = new Size(width, 600);
            return view;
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
            // What Redraw reads: the test sets it before it redraws.
            public WindowContent Drawn { get; set; }

            public WindowContent Content => Drawn ?? throw new NotSupportedException();
            // A body per tab, which the view owns and disposes.
            public Control CreateTabBody(string tabId)
            {
                var body = new Panel { Name = "body." + tabId };
                Made[tabId] = body;
                return body;
            }

            // Each tab body made, by its tab.
            public Dictionary<string, Control> Made { get; } = new Dictionary<string, Control>();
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
