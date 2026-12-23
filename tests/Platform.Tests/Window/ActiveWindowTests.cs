using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// Tests that type into a shown window, which must stay the active one: a shell window gives its keys back to Excel's loop
    /// when it is deactivated. xunit runs test classes at the same time, and one that shows its own window on the same desktop
    /// takes the activation: twice on CI a key of <see cref="ChoiceRowKeyTests"/> went to the loop so (PR #1651's gate). xunit
    /// runs this collection by itself, after the others.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public class ActiveWindowTests
    {
        public const string Name = "Types into the active window";
    }
}
