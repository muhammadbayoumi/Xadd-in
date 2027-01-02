// ModuleButtonView.cs: what a module's ribbon group and button show (design 2.5.5; guard G14). PURE, so it is
// file-linked into UI.Tests. The module's command (part (b4) of M1) adapts the snapshot into these inputs and pushes the
// result to the ribbon; this file decides, first match wins.

using System;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Modules;

namespace mbiXaddin.Core.UI
{
    /// <summary>Which row of design 2.5.5 decided the view.</summary>
    public enum ModuleButtonState { Hidden, Blocked, SwitchedOff, NoPages, Failed, Opening, CheckingPlan, Locked, RetryPending, Ready }

    /// <summary>What a press does (design 2.4.3): open the module, say the plan does not include it, or nothing.</summary>
    public enum ModuleClickAction { Ignore, Open, ShowLocked }

    /// <summary>
    /// A module's ribbon view: whether its group shows, which row decided, and the button's words and state.
    /// <see cref="RibbonButtonView.ScreenTip"/> on <see cref="Button"/> is the tip's title and <see cref="SuperTip"/> its body.
    /// </summary>
    public readonly struct ModuleRibbonView : IEquatable<ModuleRibbonView>
    {
        public ModuleRibbonView(bool groupVisible, ModuleButtonState state, RibbonButtonView button, string superTip)
        {
            GroupVisible = groupVisible;
            State = state;
            Button = button;
            SuperTip = superTip;
        }

        public bool GroupVisible { get; }

        public ModuleButtonState State { get; }

        public RibbonButtonView Button { get; }

        /// <summary>The tip's body (the state's sentence), or null when the group is hidden.</summary>
        public string SuperTip { get; }

        public bool Equals(ModuleRibbonView other)
            => GroupVisible == other.GroupVisible
               && State == other.State
               && Button.Equals(other.Button)
               && string.Equals(SuperTip, other.SuperTip, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is ModuleRibbonView other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (((int)State * 397) ^ Button.GetHashCode()) * 2 + (GroupVisible ? 1 : 0);
                return (hash * 397) ^ (SuperTip == null ? 0 : StringComparer.Ordinal.GetHashCode(SuperTip));
            }
        }

        /// <summary>The row, whether the group shows, the button and its tip body, so a failed comparison says what differed.</summary>
        public override string ToString()
            => State + (GroupVisible ? ", shown, " : ", hidden, ") + (Button.Enabled ? "enabled" : "disabled")
               + ", \"" + Button.Label + "\", \"" + Button.ScreenTip + "\", \"" + SuperTip + "\"";
    }

    /// <summary>
    /// The words a module's button says. The sentences of Blocked, SwitchedOff, Failed, RetryPending, Opening and Ready
    /// are the words approved in the Module tab study (#180, 2026-12-13);
    /// Blocked reuses <see cref="RequiredUpdateCopy.ButtonTip"/>, the words the License, Data and Icons buttons use.
    /// NoPages' sentence is the one the owner chose with picture 1 of #3212 (2027-01-02). CheckingPlan and Locked are still drafts.
    /// </summary>
    public static class ModuleButtonCopy
    {
        public static string Open(string displayName, string purposePhrase) => "Opens " + displayName + ", " + purposePhrase + ".";

        public static string Opening(string displayName) => "Opening " + displayName + "...";

        public static string Failed(string displayName)
            => "Opens " + displayName + " after you restart Excel; if it still fails, reinstall " + Identity.Product + ".";

        public static string RetryPending(string displayName)
            => "Tries once more to start " + displayName + ", which didn't start last time.";

        public static string SwitchedOff(string displayName) => "Opens " + displayName + " when it's switched back on.";

        public static string NoPages(string displayName) => "Opens " + displayName + " when its first pages are ready.";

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
        /// 4a. a module with no page to show is disabled, whatever its plan or its last start (#3210);
        /// 5. a module Failed with no retry pending is disabled until Excel restarts (amended by the owner's answer on #274);
        /// 6. a loading module is disabled and busy;
        /// 7. a capability waiting for the licence lane is disabled;
        /// 8. a locked capability stays enabled;
        /// 8a. a module that failed with its retry pending reads as RetryPending, enabled, for the press that retries (#274);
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
                return new ModuleRibbonView(false, ModuleButtonState.Hidden, new RibbonButtonView(name, null, false), null);

            if (blocked)
                return Shown(ModuleButtonState.Blocked, name, RequiredUpdateCopy.ButtonTip, false);

            if (status.Switch == ModuleSwitchState.Off || entryAccess.Access == ModuleAccess.Off)
            {
                string reason = string.IsNullOrWhiteSpace(status.SwitchReason)
                    ? ModuleButtonCopy.SwitchedOff(name)
                    : RibbonText.Clamp(status.SwitchReason);
                return Shown(ModuleButtonState.SwitchedOff, name, reason, false);
            }

            if (!module.HasPages)
                return Shown(ModuleButtonState.NoPages, name, ModuleButtonCopy.NoPages(name), false);

            if (status.Runtime == ModuleRuntimeStatus.Failed && !status.RetryPending)
                return Shown(ModuleButtonState.Failed, name, ModuleButtonCopy.Failed(name), false);

            if (status.Runtime == ModuleRuntimeStatus.Loading)
                return Shown(ModuleButtonState.Opening, name, ModuleButtonCopy.Opening(name), false);

            if (entryAccess.Access == ModuleAccess.Pending)
                return Shown(ModuleButtonState.CheckingPlan, name, ModuleButtonCopy.CheckingPlan, false);

            if (entryAccess.Access == ModuleAccess.Locked)
                return Shown(ModuleButtonState.Locked, name, ModuleButtonCopy.Locked(name), true);

            if (status.Runtime == ModuleRuntimeStatus.Failed && status.RetryPending)
                return Shown(ModuleButtonState.RetryPending, name, ModuleButtonCopy.RetryPending(name), true);

            return Shown(ModuleButtonState.Ready, name, ModuleButtonCopy.Open(name, module.PurposePhrase), true);
        }

        /// <summary>
        /// The view of a module's first entry command, from the facts its command reads in the state: the access
        /// policy decides the command's capability (design 2.7), then <see cref="From"/> decides the view. M1 has one
        /// entry command per module (design 2.2.1), so the group and its one button share the view.
        /// </summary>
        /// <param name="module">The module's descriptor.</param>
        /// <param name="status">The module's status in the state.</param>
        /// <param name="developerBuild">Whether this is a Developer build.</param>
        /// <param name="blocked">Whether a required update locks the ribbon: the latch's answer (design 2.4.3).</param>
        /// <param name="licenseLaneReady">Whether the licence lane has answered.</param>
        /// <param name="licenseActive">Whether the licence is active now.</param>
        /// <param name="tier">The licence's tier.</param>
        public static ModuleRibbonView ForEntry(ModuleDescriptor module, ModuleStatus status, bool developerBuild, bool blocked,
                                                bool licenseLaneReady, bool licenseActive, LicenseTier tier)
        {
            if (module == null) throw new ArgumentNullException(nameof(module));
            if (status == null) throw new ArgumentNullException(nameof(status));

            CapabilityDescriptor capability = module.FindCapability(module.Commands[0].CapabilityId);
            var facts = new AccessFacts(status.Switch, licenseLaneReady, licenseActive, tier);
            ModuleAccessDecision access = ModuleAccessPolicy.Decide(capability.DefaultMinTier, facts);
            return From(module, developerBuild, blocked, status, access);
        }

        /// <summary>
        /// Whether a press is blocked by a required update (design 2.4.3): the latch's answer from the last draw, or the
        /// raw flag, since a click can come before the latch has seen the notification that raised it.
        /// </summary>
        public static bool PressBlocked(bool latchBlocked, bool updateRequired) => latchBlocked || updateRequired;

        /// <summary>
        /// What a press does in each state (design 2.4.3): a click can race a state change, so the command decides again
        /// at the press. Only Ready and a pending retry open the module; Locked says the plan does not include it; every
        /// other state draws a disabled button, so the press is a race and does nothing.
        /// </summary>
        public static ModuleClickAction ClickActionFor(ModuleButtonState state)
        {
            switch (state)
            {
                case ModuleButtonState.Ready:
                case ModuleButtonState.RetryPending:
                    return ModuleClickAction.Open;
                case ModuleButtonState.Locked:
                    return ModuleClickAction.ShowLocked;
                case ModuleButtonState.Hidden:
                case ModuleButtonState.Blocked:
                case ModuleButtonState.SwitchedOff:
                case ModuleButtonState.NoPages:
                case ModuleButtonState.Failed:
                case ModuleButtonState.Opening:
                case ModuleButtonState.CheckingPlan:
                    return ModuleClickAction.Ignore;
                default:
                    throw new ArgumentOutOfRangeException(nameof(state), state, "A module button state with no click action.");
            }
        }

        private static ModuleRibbonView Shown(ModuleButtonState state, string name, string superTip, bool enabled)
            => new ModuleRibbonView(true, state, new RibbonButtonView(name, name, enabled), superTip);
    }
}
