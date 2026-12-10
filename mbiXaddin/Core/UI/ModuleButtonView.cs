// ModuleButtonView.cs: what a module's ribbon group and button show (design 2.5.5; guard G14). PURE, so it is
// file-linked into UI.Tests. The module's command (part (b4) of M1) adapts the snapshot into these inputs and pushes the
// result to the ribbon; this file decides, first match wins.

using System;
using mbiXaddin.Core.Modules;

namespace mbiXaddin.Core.UI
{
    /// <summary>Which row of design 2.5.5 decided the view.</summary>
    public enum ModuleButtonState { Hidden, Blocked, SwitchedOff, Failed, Opening, CheckingPlan, Locked, RetryPending, Ready }

    /// <summary>A module's ribbon view: whether its group shows, which row decided, and the button's words and state.</summary>
    public readonly struct ModuleRibbonView : IEquatable<ModuleRibbonView>
    {
        public ModuleRibbonView(bool groupVisible, ModuleButtonState state, RibbonButtonView button)
        {
            GroupVisible = groupVisible;
            State = state;
            Button = button;
        }

        public bool GroupVisible { get; }

        public ModuleButtonState State { get; }

        public RibbonButtonView Button { get; }

        public bool Equals(ModuleRibbonView other)
            => GroupVisible == other.GroupVisible && State == other.State && Button.Equals(other.Button);

        public override bool Equals(object obj) => obj is ModuleRibbonView other && Equals(other);

        public override int GetHashCode() => (((int)State * 397) ^ Button.GetHashCode()) * 2 + (GroupVisible ? 1 : 0);

        /// <summary>The row, whether the group shows, and the button, so a failed comparison says what differed.</summary>
        public override string ToString()
            => State + (GroupVisible ? ", shown, " : ", hidden, ") + (Button.Enabled ? "enabled" : "disabled")
               + ", \"" + Button.Label + "\", \"" + Button.ScreenTip + "\"";
    }

    /// <summary>
    /// MOCK (#180; never merges): the study's words, approved by the owner on 2026-12-09 and amended by review 1 (comment
    /// 7578264873). Each sentence is the tip's body; the tip's title is the button's label (R4). Blocked keeps the words
    /// the License, Data and Icons buttons use, <see cref="RequiredUpdateCopy.ButtonTip"/> (R5). CheckingPlan and Locked
    /// keep main's drafts: neither occurs in phase 1, since Free never locks (design 2.7; R15).
    /// </summary>
    public static class ModuleButtonCopy
    {
        public static string Open(string displayName) => Open(displayName, null);

        public static string Open(string displayName, string purpose)
            => string.IsNullOrWhiteSpace(purpose)
                ? "Opens " + displayName + "."
                : "Opens " + displayName + ", " + purpose + ".";

        public static string Opening(string displayName) => "Opening " + displayName + "...";

        public static string Failed(string displayName)
            => "Opens " + displayName + " after you restart Excel; if it still fails, reinstall " + Identity.Product + ".";

        public static string RetryPending(string displayName)
            => "Tries once more to start " + displayName + ", which didn't start last time.";

        public static string SwitchedOff(string displayName) => "Opens " + displayName + " when it's switched back on.";

        public const string CheckingPlan = "Checking your plan…";

        public static string Locked(string displayName) => displayName + " isn't included in your plan.";
    }

    /// <summary>Decides a module's ribbon view (design 2.5.5).</summary>
    public static class ModuleButtonView
    {
        /// <summary>
        /// The first row whose condition holds decides:
        /// 1. a Dark module outside a Developer build is hidden (no switch row releases it, D-M3 answer A);
        /// 2. no row hides a switched-off module's group (D-M4 answer A keeps it);
        /// 3. a required update disables the button with the words the License, Data and Icons buttons use;
        /// 4. a switched-off module is disabled, with the row's reason;
        /// 5. a module Failed with no retry pending is disabled until Excel restarts (amended by the owner's answer on #274);
        /// 6. a loading module is disabled and busy;
        /// 7. a capability waiting for the licence lane is disabled;
        /// 8. a locked capability stays enabled;
        /// 8a. MOCK (#180): a module Failed once with a retry pending stays enabled, with its own words (row 5r, #274);
        /// 9. otherwise the button is enabled.
        /// </summary>
        /// <param name="module">The module's descriptor.</param>
        /// <param name="developerBuild">Whether this is a Developer build.</param>
        /// <param name="blocked">Whether a required update locks the ribbon.</param>
        /// <param name="status">The module's status in the state.</param>
        /// <param name="entryAccess">The access policy's answer for the entry command's capability.</param>
        public static ModuleRibbonView From(ModuleDescriptor module, bool developerBuild, bool blocked,
                                            ModuleStatus status, ModuleAccessDecision entryAccess)
        {
            if (module == null) throw new ArgumentNullException(nameof(module));
            if (status == null) throw new ArgumentNullException(nameof(status));

            string name = module.DisplayName;
            if (module.Stage == ModuleReleaseStage.Dark && !developerBuild)
                return new ModuleRibbonView(false, ModuleButtonState.Hidden, new RibbonButtonView(name, null, false));

            if (blocked)
                return Shown(ModuleButtonState.Blocked, name, RequiredUpdateCopy.ButtonTip, false);

            if (status.Switch == ModuleSwitchState.Off || entryAccess.Access == ModuleAccess.Off)
            {
                string reason = string.IsNullOrWhiteSpace(status.SwitchReason)
                    ? ModuleButtonCopy.SwitchedOff(name)
                    : RibbonText.Clamp(status.SwitchReason);
                return Shown(ModuleButtonState.SwitchedOff, name, reason, false);
            }

            if (status.Runtime == ModuleRuntimeStatus.Failed && !status.RetryPending)
                return Shown(ModuleButtonState.Failed, name, ModuleButtonCopy.Failed(name), false);

            if (status.Runtime == ModuleRuntimeStatus.Loading)
                return Shown(ModuleButtonState.Opening, name, ModuleButtonCopy.Opening(name), false);

            if (entryAccess.Access == ModuleAccess.Pending)
                return Shown(ModuleButtonState.CheckingPlan, name, ModuleButtonCopy.CheckingPlan, false);

            if (entryAccess.Access == ModuleAccess.Locked)
                return Shown(ModuleButtonState.Locked, name, ModuleButtonCopy.Locked(name), true);

            // MOCK (#180): row 5 does not hold while the retry is pending (design 2.5.5), and no row after it holds here,
            // so the press that retries is enabled and says so.
            if (status.Runtime == ModuleRuntimeStatus.Failed && status.RetryPending)
                return Shown(ModuleButtonState.RetryPending, name, ModuleButtonCopy.RetryPending(name), true);

            return Shown(ModuleButtonState.Ready, name, ModuleButtonCopy.Open(name, module.Purpose), true);
        }

        private static ModuleRibbonView Shown(ModuleButtonState state, string label, string screenTip, bool enabled)
            => new ModuleRibbonView(true, state, new RibbonButtonView(label, screenTip, enabled));
    }
}
