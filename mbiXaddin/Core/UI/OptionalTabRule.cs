// OptionalTabRule.cs: which steps the ribbon takes when an optional tab is shown or hidden (design 2.5.2, MS 4.2;
// guard G5). PURE, so it is file-linked into UI.Tests. The rule "leave a tab before hiding it" was written twice in
// the ribbon, in the region tab policy and in the Repository toggle, and the Module toggle would be the third copy.
// The ribbon keeps the COM writes; this file decides them. ModuleTabRule decides the Module toggle and tab (2.5.3).

namespace mbiXaddin.Core.UI
{
    /// <summary>The steps the ribbon takes to show or hide one optional tab, in this order.</summary>
    public readonly struct OptionalTabSteps
    {
        public OptionalTabSteps(bool leaveFirst, bool newVisible, bool activateAfter)
        {
            LeaveFirst = leaveFirst;
            NewVisible = newVisible;
            ActivateAfter = activateAfter;
        }

        /// <summary>Move the user to the home tab before the tab is hidden, since they may be standing on it.</summary>
        public bool LeaveFirst { get; }

        /// <summary>Whether the tab is visible afterwards.</summary>
        public bool NewVisible { get; }

        /// <summary>Move the user to the tab just shown.</summary>
        public bool ActivateAfter { get; }
    }

    /// <summary>The one rule for showing and hiding an optional ribbon tab.</summary>
    public static class OptionalTabRule
    {
        /// <summary>
        /// The steps for one tab. <paramref name="show"/> is what the tab should be, <paramref name="isVisible"/> what
        /// it is now, and <paramref name="activateOnShow"/> whether showing it also moves the user to it: a toggle
        /// does, the region policy does not.
        /// </summary>
        public static OptionalTabSteps Decide(bool show, bool isVisible, bool activateOnShow)
            => new OptionalTabSteps(
                leaveFirst: !show && isVisible,
                newVisible: show,
                activateAfter: show && activateOnShow);
    }

    /// <summary>What the ribbon does with the Module toggle and tab after the module groups are drawn.</summary>
    public readonly struct ModuleTabSteps
    {
        public ModuleTabSteps(bool toggleVisible, bool collapse)
        {
            ToggleVisible = toggleVisible;
            Collapse = collapse;
        }

        /// <summary>Whether the Module toggle shows: only while a module group shows (default D-M2).</summary>
        public bool ToggleVisible { get; }

        /// <summary>Release the toggle and hide the tab, since no module group is left to show in it.</summary>
        public bool Collapse { get; }
    }

    /// <summary>
    /// The Module toggle follows the module groups (design 2.5.3). Office displays no tab without a visible group, so with
    /// none the toggle hides, and a tab shown or a toggle pressed is collapsed (<c>CollapseModuleTabIfEmpty</c>).
    /// </summary>
    public static class ModuleTabRule
    {
        /// <summary>The steps for the toggle and the tab.</summary>
        /// <param name="anyGroupVisible">Whether at least one module group shows.</param>
        /// <param name="toggleChecked">Whether the Module toggle is pressed.</param>
        /// <param name="tabVisible">Whether the Module tab is shown.</param>
        public static ModuleTabSteps Decide(bool anyGroupVisible, bool toggleChecked, bool tabVisible)
            => new ModuleTabSteps(
                toggleVisible: anyGroupVisible,
                collapse: !anyGroupVisible && (toggleChecked || tabVisible));
    }
}
