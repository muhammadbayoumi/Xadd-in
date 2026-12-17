using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The Module toggle follows the module groups (design 2.5.3, default D-M2): it shows only while at least one module
    /// group shows, and when the last group goes while the tab is shown or the toggle is pressed, the ribbon collapses
    /// the tab (<c>CollapseModuleTabIfEmpty</c>): the toggle is released and the tab hidden through the one helper.
    /// Office does not display a tab without a visible group, so a tab left "shown" with none would be a toggle the user
    /// presses to no effect.
    /// </summary>
    public class ModuleTabRuleTests
    {
        [Theory]
        //          anyGroup toggleChecked tabVisible   toggleVisible collapse
        [InlineData(false,   false,        false,       false,        false)]
        [InlineData(false,   true,         false,       false,        true)]
        [InlineData(false,   false,        true,        false,        true)]
        [InlineData(false,   true,         true,        false,        true)]
        [InlineData(true,    false,        false,       true,         false)]
        [InlineData(true,    true,         false,       true,         false)]
        [InlineData(true,    false,        true,        true,         false)]
        [InlineData(true,    true,         true,        true,         false)]
        public void The_toggle_shows_only_with_a_module_group_and_an_empty_tab_collapses(
            bool anyGroupVisible, bool toggleChecked, bool tabVisible, bool toggleVisible, bool collapse)
        {
            ModuleTabSteps steps = ModuleTabRule.Decide(anyGroupVisible, toggleChecked, tabVisible);

            Assert.Equal(toggleVisible, steps.ToggleVisible);
            Assert.Equal(collapse, steps.Collapse);
        }
    }
}
