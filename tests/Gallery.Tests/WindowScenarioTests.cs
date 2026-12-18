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
                    new[] { "CaptionButtons", "StatusLine", "The window", "TopRow" },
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

        private static Scenario Scenario(string state) =>
            ScenarioCatalog.All.Single(s => s.Surface == WindowScenarios.Surface && s.State == state);
    }
}
