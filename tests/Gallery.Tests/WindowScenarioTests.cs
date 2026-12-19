using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.hosting;
using mbi.platform.window;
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
        public void The_window_is_captured_in_Clay_light_and_Clay_dark_open_hidden_with_its_icons_and_over_the_page()
        {
            Assert.Equal(
                new[]
                {
                    "clay-light", "clay-dark", "clay-light-hidden", "clay-dark-hidden", "clay-light-icons", "clay-dark-icons",
                    "clay-light-over-page", "clay-dark-over-page",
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
                // 701, where B1a shows its icons and B1b is not shown; over the page both show.
                string[] parts = { "CaptionButtons", "StatusLine", "The window", "TopRow", "WidthRoot" };
                if (state.EndsWith("-icons")) parts = parts.Concat(new[] { "Sidebar", "B1a" }).ToArray();
                if (state.EndsWith("-over-page")) parts = parts.Concat(new[] { "Sidebar", "B1a", "B1b" }).ToArray();
                Assert.Equal(
                    parts.OrderBy(e => e, StringComparer.Ordinal).ToArray(),
                    scenario.Markers(form).Select(m => m.Element).OrderBy(e => e, StringComparer.Ordinal).ToArray());
            }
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
                        Assert.Equal(size.PixelsAt(dpi), form.ClientSize);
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

        private static Scenario Scenario(string state) =>
            ScenarioCatalog.All.Single(s => s.Surface == WindowScenarios.Surface && s.State == state);
    }
}
