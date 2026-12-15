using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// Guard G5's truth table (design 2.5.2, MS 4.2): the steps for showing or hiding an optional ribbon tab, for all
    /// eight combinations of what the tab should be, what it is now, and whether showing it moves the user to it. The
    /// rows are the ones the ribbon's region tab policy and Repository toggle take today.
    /// </summary>
    public class OptionalTabRuleTests
    {
        [Theory]
        // show, isVisible, activateOnShow -> leaveFirst, newVisible, activateAfter
        [InlineData(false, false, false, false, false, false)]
        [InlineData(false, false, true, false, false, false)]
        [InlineData(false, true, false, true, false, false)]
        [InlineData(false, true, true, true, false, false)]
        [InlineData(true, false, false, false, true, false)]
        [InlineData(true, false, true, false, true, true)]
        [InlineData(true, true, false, false, true, false)]
        [InlineData(true, true, true, false, true, true)]
        public void Decide_gives_the_steps_for_each_of_the_eight_combinations(
            bool show, bool isVisible, bool activateOnShow, bool leaveFirst, bool newVisible, bool activateAfter)
        {
            OptionalTabSteps steps = OptionalTabRule.Decide(show, isVisible, activateOnShow);

            Assert.Equal(leaveFirst, steps.LeaveFirst);
            Assert.Equal(newVisible, steps.NewVisible);
            Assert.Equal(activateAfter, steps.ActivateAfter);
        }

        [Fact]
        public void Hiding_a_tab_never_moves_the_user_to_it()
        {
            foreach (bool isVisible in new[] { false, true })
            {
                foreach (bool activateOnShow in new[] { false, true })
                {
                    Assert.False(OptionalTabRule.Decide(false, isVisible, activateOnShow).ActivateAfter);
                }
            }
        }

        [Fact]
        public void Only_hiding_a_visible_tab_leaves_it_first()
        {
            Assert.True(OptionalTabRule.Decide(false, true, true).LeaveFirst);
            Assert.False(OptionalTabRule.Decide(false, false, true).LeaveFirst);
            Assert.False(OptionalTabRule.Decide(true, true, true).LeaveFirst);
        }
    }
}
