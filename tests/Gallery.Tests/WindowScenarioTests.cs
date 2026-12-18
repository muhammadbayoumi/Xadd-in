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
        public void The_window_is_captured_in_Clay_light_and_Clay_dark()
        {
            Assert.Equal(
                new[] { "clay-light", "clay-dark" },
                ScenarioCatalog.All.Where(s => s.Surface == WindowScenarios.Surface).Select(s => s.State).ToArray());
        }

        [Theory]
        [InlineData("clay-light")]
        [InlineData("clay-dark")]
        public void Each_scenario_builds_a_shell_window_with_the_view_s_parts_and_its_drawn_frame(string state)
        {
            Scenario scenario = Scenario(state);
            using (Form form = ScenarioHost.Build(scenario, scenario.Sizes[0]))
            {
                var window = Assert.IsType<ShellWindow>(form);
                Assert.NotNull(window.Frame);
                Assert.False(window.Visible);
                Assert.Equal(
                    new[] { "CaptionButtons", "StatusLine", "The window", "TopRow", "WidthRoot" },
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

        private static Scenario Scenario(string state) =>
            ScenarioCatalog.All.Single(s => s.Surface == WindowScenarios.Surface && s.State == state);
    }
}
