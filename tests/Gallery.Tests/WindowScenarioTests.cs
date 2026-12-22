using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// The module window's scenarios build the shipped ShellWindow with the shipped WindowView over it, in Clay light
    /// and Clay dark. Built only, never shown: no window reaches the desktop (mbi-skills#179).
    /// </summary>
    public class WindowScenarioTests
    {
        [Fact]
        public void The_window_is_captured_in_Clay_light_and_Clay_dark_open_hidden_with_its_icons_over_the_page_and_in_C_s_states()
        {
            Assert.Equal(
                new[]
                {
                    "clay-light", "clay-dark", "clay-light-hidden", "clay-dark-hidden", "clay-light-icons", "clay-dark-icons",
                    "clay-light-over-page", "clay-dark-over-page",
                    "clay-light-account-long", "clay-dark-account-long", "clay-light-account-arabic",
                    "clay-light-no-account", "clay-dark-no-account", "contrast",
                    // C's banners and states (W-S6 part 3, #903), in each Clay pack.
                    "clay-light-empty-menu", "clay-light-loading", "clay-light-banners", "clay-light-banners-loading",
                    "clay-light-kinds", "clay-light-read-only-later", "clay-light-close-hover", "clay-light-close-focus",
                    "clay-light-arabic", "clay-light-kinds-scrolled", "clay-light-kinds-scrolled-then-fits",
                    "clay-dark-empty-menu", "clay-dark-loading", "clay-dark-banners", "clay-dark-banners-loading",
                    "clay-dark-kinds", "clay-dark-read-only-later", "clay-dark-close-hover", "clay-dark-close-focus",
                    "clay-dark-arabic", "clay-dark-kinds-scrolled", "clay-dark-kinds-scrolled-then-fits",
                    "clay-light-empty-text", "clay-light-empty-detail", "clay-dark-empty-detail", "clay-light-side-pane", "clay-dark-side-pane", "contrast-kinds",
                    // D and D5 (W-S6 part 4, #900), as a user reaches each state, in each Clay pack.
                    "clay-light-pane", "clay-light-tab-menu", "clay-light-move-menu", "clay-light-pane-left",
                    "clay-light-expanded", "clay-light-activity",
                    "clay-dark-pane", "clay-dark-tab-menu", "clay-dark-move-menu", "clay-dark-pane-left",
                    "clay-dark-expanded", "clay-dark-activity",
                    // The menus of W-S6 part 5 (#961), in each Clay pack, then G4 in contrast.
                    "clay-light-p5-account-menu", "clay-light-p5-title-menu", "clay-light-p5-more-menu",
                    "clay-dark-p5-account-menu", "clay-dark-p5-title-menu", "clay-dark-p5-more-menu", "contrast-p5-account-menu",
                    // A2.3's export split (#1191), closed and with its menu open, in Clay and Mint, light and dark, and contrast.
                    "clay-light-export", "clay-light-export-menu", "clay-dark-export", "clay-dark-export-menu",
                    "mint-light-export", "mint-light-export-menu", "mint-dark-export", "mint-dark-export-menu",
                    "contrast-export", "contrast-export-menu",
                },
                ScenarioCatalog.All.Where(s => s.Surface == WindowScenarios.Surface).Select(s => s.State).ToArray());
        }

        [Theory]
        [InlineData("clay-light")]
        [InlineData("clay-dark")]
        [InlineData("clay-light-icons")]
        [InlineData("clay-dark-over-page")]
        public void Each_scenario_builds_a_shell_window_with_the_view_s_parts_and_its_drawn_frame(string state)
        {
            Scenario scenario = Scenario(state);
            using (Form form = ScenarioHost.Build(scenario, scenario.Sizes[0]))
            {
                var window = Assert.IsType<ShellWindow>(form);
                Assert.NotNull(window.Frame);
                Assert.False(window.Visible);
                // The sidebar's place is marked where it takes a width: not at 700 with the sidebar closed, but with its icons at
                // 701, where B1a shows its icons and B1b is not shown; over the page both show. The open page has no body, so C
                // draws its empty state (W-S6 part 3, #903). D1.end's toggles stay at the row's end with the pane closed (#900).
                // A2 holds the open page's title (W-S6 part 5, #961). This page has no actions and no export, and A2.3 draws
                // nothing without one (#1191), so A2.end holds nothing and takes no width.
                string[] parts = { "A2", "CaptionButtons", "D1.end", "EmptyState", "StatusLine", "The window", "TopRow", "WidthRoot" };
                if (state.EndsWith("-icons")) parts = parts.Concat(new[] { "Sidebar", "B1a", "B2" }).ToArray();
                if (state.EndsWith("-over-page")) parts = parts.Concat(new[] { "Sidebar", "B1a", "B1b", "B2" }).ToArray();
                Assert.Equal(
                    parts.OrderBy(e => e, StringComparer.Ordinal).ToArray(),
                    scenario.Markers(form).Select(m => m.Element).OrderBy(e => e, StringComparer.Ordinal).ToArray());
            }
        }

        // D's states hold D1, D2 and D3 in the pane, and D5's its runs in the pane's place (W-S6 part 4, #900); built, never
        // shown, so the menus' states, which open on Shown, are pictured only.
        [Theory]
        [InlineData("clay-light-pane", true, false)]
        [InlineData("clay-dark-pane", true, false)]
        [InlineData("clay-light-pane-left", true, false)]
        [InlineData("clay-dark-expanded", true, false)]
        [InlineData("clay-light-activity", false, true)]
        [InlineData("clay-dark-activity", false, true)]
        public void Each_part_4_state_shows_the_pane_or_the_Activity_panel(string state, bool pane, bool activity)
        {
            Sta.Run(() =>
            {
                Scenario scenario = Scenario(state);
                using (Form form = ScenarioHost.Build(scenario, scenario.Sizes[scenario.Sizes.Count - 1]))
                {
                    string[] marked = scenario.Markers(form).Select(m => m.Element).ToArray();
                    foreach (string part in new[] { "D1", "D2", "D3" })
                        Assert.Equal(pane, marked.Contains(part));
                    // D5 shows from 1,040 logical pixels (WindowSizes.ActivityPanelShownFrom). A CI runner's 1,024-pixel
                    // screen caps the window under that, so there the open panel hides, as the width rule says it must.
                    Control widthRoot = scenario.Markers(form).Single(m => m.Element == "WidthRoot").Control;
                    bool wideEnough = widthRoot.ClientSize.Width * 96 / widthRoot.DeviceDpi >= WindowSizes.ActivityPanelShownFrom;
                    Assert.Equal(activity && wideEnough, marked.Contains("D5"));
                    Assert.Contains("D1.end", marked);
                    if (pane)
                    {
                        Control d1 = scenario.Markers(form).Single(m => m.Element == "D1").Control;
                        Control d2 = scenario.Markers(form).Single(m => m.Element == "D2").Control;
                        Assert.Same(d1.Parent, d2.Parent);
                        Assert.True(d1.Bottom <= d2.Top);
                        Control root = scenario.Markers(form).Single(m => m.Element == "WidthRoot").Control;
                        Control place = d1.Parent.Parent;
                        // The expanded pane takes the window beside the sidebar; otherwise it sits on its side of the page.
                        if (state.EndsWith("-expanded")) Assert.True(place.Width > root.ClientSize.Width / 2);
                        else Assert.Equal(state.EndsWith("-pane-left"), place.Left < root.ClientSize.Width / 2);
                    }
                    if (activity && wideEnough)
                    {
                        Control d5 = scenario.Markers(form).Single(m => m.Element == "D5").Control;
                        Assert.Equal(2, d5.Controls["D5.rows"].Controls.Count);
                    }
                }
            });
        }

        // A2 holds the open page's title and its ⌄, and A2.end its actions (W-S6 part 5, #961): the part 5 states give the page
        // three fixture actions, a main one and two for ⋯ More, and every other state's page has none. A menu opens only once
        // the window shows, so built, never shown, the part 5 states' menus are pictured only, as part 4's are.
        [Theory]
        [InlineData("clay-light", false)]
        [InlineData("clay-dark", false)]
        [InlineData("clay-light-p5-account-menu", true)]
        [InlineData("clay-light-p5-title-menu", true)]
        [InlineData("clay-light-p5-more-menu", true)]
        [InlineData("clay-dark-p5-account-menu", true)]
        [InlineData("clay-dark-p5-title-menu", true)]
        [InlineData("clay-dark-p5-more-menu", true)]
        [InlineData("contrast-p5-account-menu", true)]
        public void A2_and_A2_end_are_marked_and_the_part_5_states_show_the_page_s_fixture_actions(string state, bool actions)
        {
            Sta.Run(() =>
            {
                Scenario scenario = Scenario(state);
                using (Form form = ScenarioHost.Build(scenario, scenario.Sizes[scenario.Sizes.Count - 1]))
                {
                    Marker[] markers = scenario.Markers(form).ToArray();
                    Assert.Single(markers, m => m.Element == "A2");
                    // A2.end is marked while it holds an action: A2.3 draws nothing for a page with no export (#1191).
                    Assert.Equal(actions ? 1 : 0, markers.Count(m => m.Element == "A2.end"));
                    // A window never shown reads every part as not visible, so each item is asked whether its place is available.
                    var title = Assert.IsType<ToolStrip>(markers.Single(m => m.Element == "A2").Control);
                    Assert.Equal("Bar schedule", title.Items[WindowButtons.TitleTextName]?.Text);
                    Assert.True(Shows(title, WindowButtons.TitleMenuId));
                    var end = (ToolStrip)Descendants(form).Single(c => c.Name == "A2.end");
                    Assert.Equal(actions, Shows(end, WindowButtons.MainId));
                    Assert.Equal(actions, Shows(end, WindowButtons.MoreId));
                    if (actions) Assert.StartsWith("Fixture: ", end.Items[WindowButtons.MainId].Text, StringComparison.Ordinal);
                    // A2.3 is the page's export (#1191): these pages set none, so nothing is drawn there, and Share is gone.
                    Assert.False(Shows(end, WindowButtons.ShareId));
                }
            });
        }

        // #1191: the export states draw A2.3 as a split button, «Export PDF» with «Export CAD (DWG + DXF)» in its chevron's
        // menu, in Clay and Mint, light and dark, and in contrast; closed at 701 and wide, and with its menu open wide. Built,
        // never shown, so the open menu is pictured only.
        [Theory]
        [InlineData("clay-light-export")]
        [InlineData("clay-dark-export")]
        [InlineData("mint-light-export")]
        [InlineData("mint-dark-export")]
        [InlineData("contrast-export")]
        [InlineData("clay-light-export-menu")]
        [InlineData("clay-dark-export-menu")]
        [InlineData("mint-light-export-menu")]
        [InlineData("mint-dark-export-menu")]
        [InlineData("contrast-export-menu")]
        public void The_export_states_draw_A2_3_as_a_split_with_its_alternative(string state)
        {
            Scenario scenario = Scenario(state);
            Assert.Equal(state.EndsWith("-menu", StringComparison.Ordinal)
                ? new[] { WindowScenarios.Sizes[2] }
                : new[] { WindowScenarios.Sizes[1], WindowScenarios.Sizes[2] }, scenario.Sizes);
            Sta.Run(() =>
            {
                using (Form form = ScenarioHost.Build(scenario, scenario.Sizes[scenario.Sizes.Count - 1]))
                {
                    var end = Assert.IsType<ToolStrip>(scenario.Markers(form).Single(m => m.Element == "A2.end").Control);
                    var split = Assert.IsAssignableFrom<ToolStripSplitButton>(end.Items[WindowButtons.ShareId]);
                    Assert.Same(split, WindowScenarios.ExportSplitOf(form));
                    Assert.True(split.Available);
                    Assert.True(split.Enabled);
                    Assert.Equal("Export PDF", split.Text);
                    Assert.Equal("Export options", split.DropDown.AccessibleName);
                    Assert.Equal(new[] { "Export CAD (DWG + DXF)" }, split.DropDownItems.Cast<ToolStripItem>().Select(i => i.Text));
                    Assert.True(Shows(end, WindowButtons.MainId));
                    Assert.True(Shows(end, WindowButtons.MoreId));
                }
            });
        }

        // Each part 5 state's sizes (W-S6 part 5, #961): G4, the account menu, at 701, where the sidebar first shows, and
        // wide; G1, the title menu, and ⋯ More's wide only. No window is built: the sizes are read.
        [Theory]
        [InlineData("clay-light-p5-account-menu", new[] { 701, 1100 })]
        [InlineData("clay-dark-p5-account-menu", new[] { 701, 1100 })]
        [InlineData("contrast-p5-account-menu", new[] { 701, 1100 })]
        [InlineData("clay-light-p5-title-menu", new[] { 1100 })]
        [InlineData("clay-dark-p5-title-menu", new[] { 1100 })]
        [InlineData("clay-light-p5-more-menu", new[] { 1100 })]
        [InlineData("clay-dark-p5-more-menu", new[] { 1100 })]
        public void Each_part_5_state_is_pictured_at_its_sizes(string state, int[] widths)
        {
            // The widths only choose which of the two lists is expected; the sizes are compared with the window's own.
            ScenarioSize[] expected = widths.Length == 1
                ? new[] { WindowScenarios.Sizes[2] }
                : new[] { WindowScenarios.Sizes[1], WindowScenarios.Sizes[2] };
            Assert.Equal(expected, Scenario(state).Sizes);
        }

        // ShellHost makes the window and its parts inside a Per Monitor v2 block (#545); the gallery pictures the same window.
        [Theory]
        [InlineData("clay-light")]
        [InlineData("clay-dark")]
        public void The_window_is_made_Per_Monitor_v2_aware_as_ShellHost_makes_it(string state)
        {
            Sta.Run(() =>
            {
                Scenario scenario = Scenario(state);
                using (Form form = ScenarioHost.Build(scenario, scenario.Sizes[0]))
                {
                    Assert.Equal("PerMonitorV2", Native.WindowAwareness(form.Handle));
                }
            });
        }

        [Theory]
        [InlineData("clay-light", "clay.light")]
        [InlineData("clay-dark", "clay.dark")]
        public void Each_scenario_draws_its_own_pack_and_shows_the_view(string state, string packId)
        {
            Sta.Run(() =>
            {
                Pack pack = packId == "clay.dark" ? PackRegistry.ClayDark : PackRegistry.ClayLight;
                Color background = WindowTheme.From(pack).Background;
                Scenario scenario = Scenario(state);
                using (Form form = ScenarioHost.Build(scenario, scenario.Sizes[0]))
                {
                    // Show names the window (the Form's text) and the view's parts take the pack's fill.
                    Assert.Equal("Piles.xlsx - RebarX", form.Text);
                    Control top = scenario.Markers(form).Single(m => m.Element == "TopRow").Control;
                    Assert.Equal(background, top.BackColor);
                }
            });
        }

        [Fact]
        public void Disposing_the_window_disposes_its_hidden_owner()
        {
            Sta.Run(() =>
            {
                Scenario scenario = Scenario("clay-light");
                IntPtr owner;
                using (Form form = ScenarioHost.Build(scenario, scenario.Sizes[0]))
                {
                    owner = ((ShellWindow)form).OwnerHandle;
                    Assert.NotNull(Control.FromHandle(owner));
                }
                Assert.Null(Control.FromHandle(owner));
            });
        }

        [Theory]
        [InlineData(96, 700, 701, 1100)]
        [InlineData(120, 875, 877, 1375)]  // 876.25 holds 700.8: 877 is the first that holds 701
        [InlineData(144, 1050, 1052, 1650)]
        [InlineData(168, 1225, 1227, 1925)]
        public void The_window_is_pictured_at_the_sidebar_s_breakpoint_and_wide_in_logical_pixels(int dpi, int hidden, int shown, int wide)
        {
            Assert.Equal(new[] { "700x480", "701x480", "1100x600" }, WindowScenarios.Sizes.Select(z => z.Name).ToArray());
            Assert.Equal(new[] { hidden, shown, wide }, WindowScenarios.Sizes.Select(z => z.PixelsAt(dpi).Width).ToArray());
            Assert.All(WindowScenarios.Sizes, z => Assert.Equal(z.Name,
                DpiScale.ToLogical(z.PixelsAt(dpi).Width, dpi) + "x" + DpiScale.ToLogical(z.PixelsAt(dpi).Height, dpi)));
        }

        // At 700 the sidebar takes no width; one logical pixel wider its place takes 320 (#754).
        [Theory]
        [InlineData("clay-light")]
        [InlineData("clay-dark")]
        public void The_sidebar_s_place_shows_from_701_logical_pixels(string state)
        {
            Sta.Run(() =>
            {
                Scenario scenario = Scenario(state);
                foreach (ScenarioSize size in scenario.Sizes)
                {
                    using (Form form = ScenarioHost.Build(scenario, size))
                    {
                        int dpi = ((ShellWindow)form).Dpi;
                        // The client Windows gave the window is its scenario's size (#1526). A CI runner's 1,024-pixel screen
                        // caps the 1,100-wide window, as for D5 above: there only its width falls short, at the desktop's width.
                        Size asked = size.PixelsAt(dpi);
                        Assert.Equal(asked.Height, form.ClientSize.Height);
                        int desktop = Native.Monitors().Select(m => m.Bounds).Aggregate(Rectangle.Union).Width;
                        Assert.True(form.ClientSize.Width == asked.Width || (form.ClientSize.Width < asked.Width && form.Width >= desktop),
                            $"{size}: the client is {form.ClientSize} in a window {form.Width} wide, on a desktop {desktop} wide.");
                        bool shown = size.LogicalSize.Value.Width > 700;
                        Marker[] sidebar = scenario.Markers(form).Where(m => m.Element == "Sidebar").ToArray();
                        Assert.Equal(shown ? 1 : 0, sidebar.Length);
                        if (shown) Assert.Equal(DpiScale.ToPixels(320, dpi), sidebar[0].Control.Width);
                    }
                }
            });
        }

        // A1's toggle pressed once the window has its size, as a user presses it (#807): wider than 700 the sidebar turns to
        // its icons, 48 wide; at 700 it opens over the page, 320 wide, and the page keeps its width under it.
        [Theory]
        [InlineData("clay-light-icons")]
        [InlineData("clay-dark-icons")]
        public void The_icons_state_is_pictured_wider_than_700_with_the_sidebar_48_wide(string state)
        {
            Sta.Run(() =>
            {
                Scenario scenario = Scenario(state);
                Assert.Equal(new[] { "701x480", "1100x600" }, scenario.Sizes.Select(z => z.Name).ToArray());
                foreach (ScenarioSize size in scenario.Sizes)
                {
                    using (Form form = ScenarioHost.Build(scenario, size))
                    {
                        int dpi = ((ShellWindow)form).Dpi;
                        Control sidebar = scenario.Markers(form).Single(m => m.Element == "Sidebar").Control;
                        Assert.Equal(DpiScale.ToPixels(48, dpi), sidebar.Width);
                        Control root = scenario.Markers(form).Single(m => m.Element == "WidthRoot").Control;
                        // The page starts where the icons end.
                        Assert.Contains(root.Controls.Cast<Control>(), c => c != sidebar && c.Left == sidebar.Right && c.Width > 0);
                    }
                }
            });
        }

        // Turned off by the toggle wider than 700, the sidebar hides fully by default, and the page takes the whole width
        // (#807 -7846441125).
        [Theory]
        [InlineData("clay-light-hidden")]
        [InlineData("clay-dark-hidden")]
        public void The_hidden_state_is_pictured_wider_than_700_with_the_page_taking_the_whole_width(string state)
        {
            Sta.Run(() =>
            {
                Scenario scenario = Scenario(state);
                Assert.Equal(new[] { "701x480", "1100x600" }, scenario.Sizes.Select(z => z.Name).ToArray());
                foreach (ScenarioSize size in scenario.Sizes)
                {
                    using (Form form = ScenarioHost.Build(scenario, size))
                    {
                        Assert.DoesNotContain(scenario.Markers(form), m => m.Element == "Sidebar");
                        Control root = scenario.Markers(form).Single(m => m.Element == "WidthRoot").Control;
                        // A window never shown reads every part as not visible, so the page is found by its bounds.
                        Assert.Contains(root.Controls.Cast<Control>(), c => c.Left == 0 && c.Width == root.Width);
                    }
                }
            });
        }

        [Theory]
        [InlineData("clay-light-over-page")]
        [InlineData("clay-dark-over-page")]
        public void The_over_page_state_is_pictured_at_700_with_the_sidebar_over_the_page(string state)
        {
            Sta.Run(() =>
            {
                Scenario scenario = Scenario(state);
                Assert.Equal(new[] { "700x480" }, scenario.Sizes.Select(z => z.Name).ToArray());
                using (Form form = ScenarioHost.Build(scenario, scenario.Sizes[0]))
                {
                    int dpi = ((ShellWindow)form).Dpi;
                    Control sidebar = scenario.Markers(form).Single(m => m.Element == "Sidebar").Control;
                    Control root = scenario.Markers(form).Single(m => m.Element == "WidthRoot").Control;
                    Assert.Equal(new Rectangle(0, 0, DpiScale.ToPixels(320, dpi), root.Height), sidebar.Bounds);
                    // Drawn on top, and the page under it keeps the whole width.
                    Assert.Equal(0, root.Controls.GetChildIndex(sidebar));
                    Assert.Contains(root.Controls.Cast<Control>(), c => c != sidebar && c.Left == 0 && c.Width == root.Width);
                    // B1b holds RebarX's pages, as the core's tests hold its first version.
                    var pages = (TreeView)scenario.Markers(form).Single(m => m.Element == "B1b").Control;
                    Assert.Equal(new[] { "RebarX" }, pages.Nodes.Cast<TreeNode>().Select(n => n.Text));
                }
            });
        }

        // B2 (part 2c, #807): every state shows the fixture account; its own states, at 701 where the sidebar first shows,
        // show the longest words, a right-to-left name, the product where nobody is signed in, and Windows' contrast colours.
        [Theory]
        [InlineData("clay-light", "Fixture User \u00B7 Premium")]
        [InlineData("clay-dark-over-page", "Fixture User \u00B7 Premium")]
        [InlineData("clay-light-account-long", "Fixture: a registered name long enough to need the ellipsis \u00B7 Premium (Unverified)")]
        [InlineData("clay-dark-account-long", "Fixture: a registered name long enough to need the ellipsis \u00B7 Premium (Unverified)")]
        [InlineData("clay-light-account-arabic", "\u0645\u0633\u062A\u062E\u062F\u0645 \u062A\u062C\u0631\u064A\u0628\u064A \u00B7 Standard")]
        [InlineData("clay-light-no-account", "RebarX")]
        [InlineData("clay-dark-no-account", "RebarX")]
        [InlineData("contrast", "Fixture User \u00B7 Premium")]
        public void B2_shows_each_state_s_account_at_the_sidebar_s_foot(string state, string line)
        {
            Sta.Run(() =>
            {
                Scenario scenario = Scenario(state);
                // At 701, where the sidebar first shows; the over-page state is pictured at 700 only, the sidebar over the page.
                ScenarioSize size = scenario.Sizes.FirstOrDefault(z => z.Name == "701x480") ?? scenario.Sizes.Single();
                if (!state.EndsWith("-over-page")) Assert.Equal("701x480", size.Name);
                using (Form form = ScenarioHost.Build(scenario, size))
                {
                    var foot = (ToolStrip)scenario.Markers(form).Single(m => m.Element == "B2").Control;
                    ToolStripItem account = Assert.Single(foot.Items.Cast<ToolStripItem>());
                    Assert.Equal(line, account.Text);
                    if (state == "contrast") Assert.Equal(SystemColors.Window, foot.BackColor);
                }
            });
        }

        // C's states (W-S6 part 3, #903): the banners the state shows, pinned first, then the empty state or the skeleton under
        // them. The skeleton is built still: the gallery reads Windows' animation as off, so a capture never catches a pulse.
        [Theory]
        [InlineData("clay-light-empty-menu", "", "EmptyState")]
        [InlineData("clay-light-loading", "", "Skeleton")]
        [InlineData("clay-dark-banners", "The workbook is read-only|Fixture: 2 choice lists", "EmptyState")]
        [InlineData("clay-dark-banners-loading", "The workbook is read-only|Fixture: 2 choice lists", "Skeleton")]
        [InlineData("clay-light-kinds", "Fixture: Excel is busy|Fixture: 3 piles|Fixture: 2 choice lists", "EmptyState")]
        [InlineData("contrast-kinds", "Fixture: Excel is busy|Fixture: 3 piles|Fixture: 2 choice lists", "EmptyState")]
        public void C_s_states_show_their_banners_then_the_empty_state_or_the_skeleton(string state, string banners, string under)
        {
            Sta.Run(() =>
            {
                Scenario scenario = Scenario(state);
                using (Form form = ScenarioHost.Build(scenario, scenario.Sizes[0]))
                {
                    Marker[] markers = scenario.Markers(form).ToArray();
                    // Each banner is named by its words, read top to bottom; the one that stops the work comes first.
                    string[] shown = markers.Where(m => m.Element == "BannerBar").OrderBy(m => TopIn(form, m.Control))
                        .Select(m => m.Control.AccessibleName).ToArray();
                    string[] wanted = banners.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                    Assert.Equal(wanted.Length, shown.Length);
                    for (int i = 0; i < wanted.Length; i++) Assert.StartsWith(wanted[i], shown[i], StringComparison.Ordinal);
                    Assert.Single(markers, m => m.Element == under);
                    Control skeleton = markers.SingleOrDefault(m => m.Element == "Skeleton")?.Control;
                    if (skeleton != null) Assert.False(Pulses(skeleton));
                }
            });
        }

        // A part's top in the window: a window never shown has no screen place, so its parents' tops are added.
        private static int TopIn(Form form, Control part)
        {
            int top = 0;
            for (Control c = part; c != null && c != form; c = c.Parent) top += c.Top;
            return top;
        }

        // The platform's own part, read by its internal property: whether its bars pulse.
        private static bool Pulses(Control skeleton) => (bool)skeleton.GetType()
            .GetProperty("Pulses", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(skeleton);

        // The empty state holds RebarX's choice then its action (6e2, #497); the action reads its place, so it is inactive
        // while a banner stops the work, with its reason on its own line under its name (W-S6 part 3, #903).
        [Fact]
        public void The_empty_state_s_action_is_inactive_while_a_banner_stops_the_work()
        {
            Sta.Run(() =>
            {
                Scenario open = Scenario("clay-light-empty-menu");
                using (Form form = ScenarioHost.Build(open, open.Sizes[0]))
                {
                    Control action = Descendants(form).Single(c => c.Name == "C1.action");
                    Assert.True(action.Enabled);
                    Assert.Equal("Choose element", Descendants(form).Single(c => c.Name == "C1.choice").AccessibleName);
                }
                Scenario banners = Scenario("clay-light-banners");
                using (Form form = ScenarioHost.Build(banners, banners.Sizes[0]))
                {
                    Control action = Descendants(form).Single(c => c.Name == "C1.action");
                    Assert.False(action.Enabled);
                    // The fixture gives no reason, so the window says its own: "Not available yet" (WindowWords.NotDecided).
                    Assert.Equal("Not available yet", action.AccessibleDescription);
                }
            });
        }

        private static System.Collections.Generic.IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }

        // Whether a strip holds an item of that name that shows: not a missing one, nor one the page leaves out or hides.
        private static bool Shows(ToolStrip strip, string id) => strip.Items[id]?.Available ?? false;

        private static Scenario Scenario(string state) =>
            ScenarioCatalog.All.Single(s => s.Surface == WindowScenarios.Surface && s.State == state);
    }
}
