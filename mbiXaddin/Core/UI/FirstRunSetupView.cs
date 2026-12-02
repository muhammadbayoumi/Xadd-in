/* ========================================================================================================
 * FILE: FirstRunSetupView.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * What the first-run "Setup" group shows (issue #30; design reference D33, D34; the owner's word table,
 * ruling 8A). Pure: the ribbon adapts the result onto three native controls and writes nothing else.
 *
 *   grpFirstRunSetup  "Setup"            — the same title in every state
 *   btnFirstRunSetup  large button       — "Setting up..." (disabled) / "Retry setup" / the update button
 *   lblFirstRunSetupStatus               — the bar and its number / "Setup didn't finish" / "Update required"
 *   lblFirstRunSetupDetail               — what is happening / the cause and its fix / what the update means
 *
 * The words follow Supabase's copywriting rules at the pin the design reference uses
 * (apps/design-system/content/docs/copywriting.mdx@86c813ec): say what went wrong, then how to fix it;
 * be specific; no blame or apology; a button names its outcome; sentence case; and, from its
 * connect-interstitials pattern, a title that stays the same while the body changes.
 * ======================================================================================================== */

using System;
using mbiXaddin.Core.Setup;

namespace mbiXaddin.Core.UI
{
    /// <summary>The words of the setup group, in one place (ruling 8A).</summary>
    public static class SetupCopy
    {
        /// <summary>The group's title. The same in every state, so the group never re-flows its header.</summary>
        public const string GroupLabel = "Setup";

        // ── Running ──
        public const string Running = "Setting up...";
        public const string RunningScreenTip = "Set up mbiX add-in";
        public const string RunningSuperTip =
            "Downloads the icons, settings and data the add-in needs. This happens once. " +
            "The rest of the ribbon appears when it finishes.";
        public const string DownloadingDetail = "Downloading icons and data";

        /// <summary>Shown from the seventh second (D34): only a wait that long needs to be explained.</summary>
        public const string LongWaitDetail = "This happens once. It can take a few minutes.";

        // ── Didn't finish ──
        public const string RetryButton = "Retry setup";
        public const string RetryScreenTip = "Retry setup";
        public const string NotFinished = "Setup didn't finish";
        public const string RetryTail =
            " The rest of the ribbon appears when setup finishes. Setup also retries by itself when the connection returns.";

        // ── Required update (ruling 4B) ──
        public const string UpdateRequired = "Update required";
        public const string UpdateDetail = "Install it. Setup continues after Excel restarts.";
        public const string UpdateSuperTip =
            "This version must be updated before setup can finish. Install the update; setup continues after Excel restarts.";

        /// <summary>
        /// What went wrong, then how to fix it. The two numbers are read from the watchdog, so a threshold
        /// changed after the throttled-network test changes the sentence with it.
        /// </summary>
        public static string Cause(SetupFailureCause cause)
        {
            switch (cause)
            {
                case SetupFailureCause.Offline:
                    return "No internet connection. Connect and retry.";
                case SetupFailureCause.NoProgress:
                    return $"No progress for {(int)SetupWatchdog.NoProgressLimit.TotalSeconds} seconds. Check the connection.";
                case SetupFailureCause.TookTooLong:
                    return $"Not finished after {(int)SetupWatchdog.Ceiling.TotalMinutes} minutes. Check the connection.";
                case SetupFailureCause.LicenceUnverified:
                    return "Couldn't verify your licence. Check the connection.";
                default:
                    return "Download failed. Check the connection and retry.";
            }
        }
    }

    /// <summary>
    /// Office built-in images (imageMso). The downloaded icon set does not exist yet on the one run this
    /// group appears, so it cannot wear a downloaded icon (design reference R7: no icons_map entry).
    /// </summary>
    public static class SetupImages
    {
        public const string Running = "RefreshAll";
        public const string Retry = "Refresh";
        public const string Update = "RefreshAll";
    }

    /// <summary>What a click on the setup button does.</summary>
    public enum SetupButtonAction
    {
        /// <summary>The button is a status while setup runs; it is disabled.</summary>
        None,

        /// <summary>Run every required step that has not arrived (ruling 1: Retry only).</summary>
        Retry,

        /// <summary>Run the update command, as btnCheckUpdates would (ruling 4B).</summary>
        InstallUpdate
    }

    /// <summary>Everything the setup group shows for one state. Value type, so the ribbon can skip unchanged writes.</summary>
    public readonly struct SetupGroupView
    {
        public bool GroupVisible { get; }

        /// <summary>
        /// The rest of the ribbon stays hidden. True for every state but success and "not needed" — a
        /// failure never reveals it (ruling 1), and neither does a required update (ruling 4B).
        /// </summary>
        public bool KeepRibbonHidden { get; }

        public RibbonButtonView Button { get; }
        public string SuperTip { get; }
        public string ImageMso { get; }
        public SetupButtonAction Action { get; }
        public string StatusLine { get; }
        public string DetailLine { get; }

        public SetupGroupView(
            bool groupVisible, bool keepRibbonHidden, RibbonButtonView button, string superTip,
            string imageMso, SetupButtonAction action, string statusLine, string detailLine)
        {
            GroupVisible = groupVisible;
            KeepRibbonHidden = keepRibbonHidden;
            Button = button;
            SuperTip = superTip;
            ImageMso = imageMso;
            Action = action;
            StatusLine = statusLine;
            DetailLine = detailLine;
        }

        public static SetupGroupView Hidden { get; } = new SetupGroupView(
            false, false, new RibbonButtonView(SetupCopy.Running, SetupCopy.RunningScreenTip, false),
            SetupCopy.RunningSuperTip, SetupImages.Running, SetupButtonAction.None, string.Empty, string.Empty);
    }

    public static class FirstRunSetupView
    {
        /// <summary>When the second line starts explaining the wait (D34, after Studio's cold-load shell).</summary>
        public static readonly TimeSpan LongWaitAfter = TimeSpan.FromSeconds(7);

        /// <param name="setup">The coordinator's latest snapshot.</param>
        /// <param name="updateLocked">
        /// The ribbon's required-update latch (RequiredUpdateLock.IsLocked), not the raw
        /// IsBlockedByRequiredUpdate flag: the latch holds through Checking, Installing and Error, so the
        /// button does not flicker back to "Retry setup" in the middle of an install.
        /// </param>
        /// <param name="updateButton">
        /// What btnCheckUpdates itself would show (UpdateButtonView.From). The setup group borrows it whole
        /// rather than wording the update a second time: one vocabulary, one enabled rule, and the name the
        /// update pane tells the user to click ("Critical Update").
        /// </param>
        public static SetupGroupView From(SetupSnapshot setup, bool updateLocked, RibbonButtonView updateButton)
        {
            if (setup == null || !setup.IsActive) return SetupGroupView.Hidden;

            // Ranked first: a required update's caption is an instruction, and the update is the only way
            // forward. Setup keeps running underneath; the button simply speaks for the update until the
            // lock lifts.
            if (updateLocked)
                return new SetupGroupView(
                    groupVisible: true, keepRibbonHidden: true,
                    button: new RibbonButtonView(updateButton.Label, updateButton.ScreenTip, updateButton.Enabled),
                    superTip: SetupCopy.UpdateSuperTip,
                    imageMso: SetupImages.Update,
                    action: SetupButtonAction.InstallUpdate,
                    statusLine: SetupCopy.UpdateRequired,
                    detailLine: SetupCopy.UpdateDetail);

            if (setup.Phase == SetupPhase.Failed)
            {
                string cause = SetupCopy.Cause(setup.Cause);
                return new SetupGroupView(
                    groupVisible: true, keepRibbonHidden: true,
                    button: new RibbonButtonView(SetupCopy.RetryButton, SetupCopy.RetryScreenTip, enabled: true),
                    superTip: cause + SetupCopy.RetryTail,
                    imageMso: SetupImages.Retry,
                    action: SetupButtonAction.Retry,
                    statusLine: SetupCopy.NotFinished,
                    detailLine: cause);
            }

            // Running. The bar is the status line and nowhere else: one bar on screen, always visible, never
            // behind a hover.
            return new SetupGroupView(
                groupVisible: true, keepRibbonHidden: true,
                button: new RibbonButtonView(SetupCopy.Running, SetupCopy.RunningScreenTip, enabled: false),
                superTip: SetupCopy.RunningSuperTip,
                imageMso: SetupImages.Running,
                action: SetupButtonAction.None,
                statusLine: ProgressBarText.Bracketed(setup.Percent),
                detailLine: setup.Elapsed >= LongWaitAfter ? SetupCopy.LongWaitDetail : SetupCopy.DownloadingDetail);
        }
    }
}
