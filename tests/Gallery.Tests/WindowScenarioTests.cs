using System.Linq;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.hosting;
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
            Scenario scenario = ScenarioCatalog.All.Single(s => s.Surface == WindowScenarios.Surface && s.State == state);
            using (Form form = ScenarioHost.Build(scenario, scenario.Sizes[0]))
            {
                var window = Assert.IsType<ShellWindow>(form);
                Assert.NotNull(window.Frame);
                Assert.False(window.Visible);
                Assert.Equal(
                    new[] { "CaptionButtons", "StatusLine", "The window", "TopRow" },
                    scenario.Markers(form).Select(m => m.Element).OrderBy(e => e, System.StringComparer.Ordinal).ToArray());
            }
        }
    }
}
