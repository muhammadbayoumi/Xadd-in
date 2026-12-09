/* ========================================================================================================
 * FILE: FirstRunSetupView.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * What the first-run "Setup" group shows (issue #30; design reference D33, D34; the owner's word table,
 * ruling 8A). Pure: the ribbon adapts the result onto three native controls and writes nothing else.
 *
 *   grpFirstRunSetup  "Setup"            — the same title in every state; set in mbiXRibbon.Designer.cs
 *   btnFirstRunSetup  large button       — "Setting up..." (disabled) / "Retry setup" / the update button
 *   lblFirstRunSetupStatus               — the bar and its number / "Setup didn't finish" / "Install the update to continue"
 *   lblFirstRunSetupDetail               — what is happening / the cause and its fix / what the update means
 *
 * MOCK (#237; never merges): the owner's three running lines (2026-12-08). The status line holds the words,
 * "Getting the add-in ready...", the detail line holds the bar and its number, and a third label,
 * lblFirstRunSetupNote, holds the note from the seventh second (D34). The note is empty in every other state.
 *
 * The words follow Supabase's copywriting rules at the pin the design reference uses
 * (apps/design-system/content/docs/copywriting.mdx@86c813ec): say what went wrong, then how to fix it;
 * be specific; no blame or apology; a button names its outcome; sentence case; and, from its
 * connect-interstitials pattern, a title that stays the same while the body changes.
 * ======================================================================================================== */

using System;
using System.Globalization;
using mbiXaddin.Core.Setup;

namespace mbiXaddin.Core.UI
{
    /// <summary>The words of the setup group, in one place (ruling 8A).</summary>
    public static class SetupCopy
    {
        // The group's title is NOT here. The ribbon never writes it at run time: it comes from
        // mbiXRibbon.Designer.cs, where a wiring guard pins it. A GroupLabel constant used to sit here,
        // documented as the title and read by nothing but its own test - so renaming it, as its doc invited,
        // changed nothing on screen. One place decides the title, and it is the Designer.

        // ── Running ──
        public const string Running = "Setting up...";
        /// <summary>The product name comes from Identity.Product, its one source (owner decision 3).</summary>
        public const string RunningScreenTip = "Set up " + Identity.Product;
        // MOCK (#237; never merges): the owner's one sentence of 2026-12-08, starting with a verb as Microsoft's
        // ribbon guide asks (cmd-ribbons.md:704). It replaces "Downloads the icons, settings and data the add-in
        // needs. This happens once. The rest of the ribbon appears when it finishes."
        public const string RunningSuperTip =
            "Gets the add-in ready and shows the rest of the ribbon when it finishes.";
        public const string DownloadingDetail = "Downloading icons and data";

        // MOCK (#237; never merges): the line the owner chose on 2026-12-08 in place of DownloadingDetail. It is
        // general, starts with a verb and ends with an ellipsis (Microsoft's progress label), and it does not
        // repeat the button's "Setting up...".
        public const string Preparing = "Getting the add-in ready...";

        /// <summary>Shown from the seventh second (D34): only a wait that long needs to be explained.</summary>
        public const string LongWaitDetail = "This happens once. It can take a few minutes.";

        // ── Didn't finish ──
        public const string RetryButton = "Retry setup";
        public const string RetryScreenTip = "Retry setup";
        public const string NotFinished = "Setup didn't finish";
        public const string RetryTail =
            " The rest of the ribbon appears when setup finishes. Setup also retries by itself when the connection returns.";

        // MOCK (#225, stage 4; never merges): a refused save has no self-retry, so its tail makes no such promise.
        public const string SaveRefusedTail = " The rest of the ribbon appears when setup finishes.";

        public static string TailFor(SetupFailureCause cause)
            => IsRefusedSave(cause) ? SaveRefusedTail : RetryTail;

        // MOCK (#225; never merges): the owner's answers of 2026-12-08 (D3 and after). Each failed tooltip is one
        // sentence that starts with a verb; the cause stays on the group's second line, so the tooltip no longer
        // repeats it. A refused save is not retried by itself, so its sentence makes no such promise.
        public const string RefusedSaveSuperTip = "Runs setup again and shows the rest of the ribbon when it finishes.";

        // MOCK (#225; never merges): the owner's one-button flow of 2026-12-08 (#225 comments 7517001037 and
        // 7517639136). No Retry at all: from the first failure the button shows the rest of the ribbon, and the
        // Setup group leaves with it for this Excel session. Setup still retries by itself when the connection
        // returns, and on the next start.
        // MOCK (#225; never merges): the owner asked on 2026-12-09 for labels that carry the identity; the ribbon's
        // mock timer switches them live from %TEMP%\mbix-mock-live.txt ("label=..."), so one Excel start draws them all.
        // MOCK (#225; never merges): the owner chose "Show mbiX add-in" on 2026-12-09 (#225 comment 7543079212); the
        // product name comes from Identity.Product, its one source. The tooltip is the owner's choice of the same day
        // (#225 comment 7549182203): it starts with a verb and promises nothing the icon lane cannot keep.
        public static string ShowRibbonButton => StudyMockLive.ShowRibbonLabel ?? ("Show " + Identity.Product);
        public static string ShowRibbonScreenTip => ShowRibbonButton.Replace((char)0xA0, ' ');
        public const string ShowRibbonSuperTip = "Shows the add-in's tools now, without waiting for setup to finish.";
        public const string ConnectionSuperTip = "Runs setup again, which also happens by itself when the connection returns.";

        public static bool IsRefusedSave(SetupFailureCause cause)
            => cause == SetupFailureCause.DiskFull || cause == SetupFailureCause.DiskFullNoDrive
               || cause == SetupFailureCause.AccessDenied || cause == SetupFailureCause.SaveRefused
               || cause == SetupFailureCause.AccessDeniedOptionB;

        public static string FailedSuperTip(SetupFailureCause cause)
            => IsRefusedSave(cause) ? RefusedSaveSuperTip : ConnectionSuperTip;

        // MOCK (#225 SF3, stage 4 of 2026-12-09; never merges): the cause line's tooltip names the folder the short
        // storage lines drop, with its Windows variable, as the icon tooltip writes one (IconCommand.cs:487).
        public static string StorageFolderTip
            => "Setup couldn't write to %LOCALAPPDATA%\\" + Identity.VendorKey + "\\" + Identity.StorageKey + ".";

        // MOCK (#225; never merges): D4 and D5 of 2026-12-08. The failed state's third line counts this Excel
        // session's attempts (the boot's, each press and each automatic retry) and gives the last one's time in
        // 24-hour form. One attempt draws nothing, so the first failure looks as #225 drew it. Not a sentence,
        // so no period.
        public static string AttemptsLine(int attempts, DateTime lastAttemptAt)
            => attempts < 2
                ? string.Empty
                : "Tried " + attempts.ToString(System.Globalization.CultureInfo.InvariantCulture) + " times, last at "
                  + lastAttemptAt.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);

        // ── Required update (ruling 4B) ──
        // The status line gives an instruction, not a name. The state already has its one name - the
        // button above reads UpdateLabels.Critical, "Critical Update", and so do the pane title and its
        // instruction - and "Update required" beside it was the pairing commit 096104c removed elsewhere
        // ("one state wore two names on one screen"; RequiredUpdateCopyTests: "One state, one name").
        public const string UpdateStatus = "Install the update to continue";
        public const string UpdateDetail = "Setup continues after Excel restarts.";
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
                    // MOCK (#225; never merges): the lines without a Retry, as the owner chose them (7517639136).
                    return "No internet connection. Setup retries when you connect.";
                case SetupFailureCause.NoProgress:
                    return "No progress for " + Duration(SetupWatchdog.NoProgressLimit) + ". Try another network.";
                case SetupFailureCause.TookTooLong:
                    return "Not finished after " + Duration(SetupWatchdog.Ceiling) + ". Try another network.";
                case SetupFailureCause.LicenceUnverified:
                    return "Couldn't verify your licence. Try another network.";
                // MOCK (#225, stage 4; never merges): the proposal's sentences, as the owner chose them.
                case SetupFailureCause.DiskFull:
                    return "Drive C is full. Free up space, then restart Excel.";
                // MOCK (#225, SF4 of the fourth review; never merges): "short=1" in the live file draws the shorter
                // versions beside the chosen ones (#225 comment 7548943118, "Shorter lines").
                case SetupFailureCause.DiskFullNoDrive:
                    return StudyMockLive.ShortLines
                        ? "The disk is full. Free up space, then restart Excel."
                        : "The disk holding setup files is full. Free up space, then restart Excel.";
                // MOCK (#225; never merges): D2 is B since 2026-12-08 (the owner, after the third review). A was
                // "You don't have permission to save setup files. Check folder permissions."
                case SetupFailureCause.AccessDenied:
                    return StudyMockLive.ShortLines
                        ? "Access denied. Check permissions, then restart Excel."
                        : "Access denied for setup files. Check permissions, then restart Excel.";
                case SetupFailureCause.SaveRefused:
                    return "Couldn't save setup files. Restart Excel.";
                case SetupFailureCause.AccessDeniedOptionB:
                    return StudyMockLive.ShortLines
                        ? "Access denied. Check permissions, then restart Excel."
                        : "Access denied for setup files. Check permissions, then restart Excel.";
                default:
                    return "Download failed. Try another network.";
            }
        }

        /// <summary>
        /// A threshold in words, the one renderer for it. Whole minutes read as minutes, anything else as
        /// seconds, singular or plural, never truncated. An (int) cast used to turn a 150-second ceiling into
        /// "Not finished after 2 minutes" while the watchdog fired at 2.5, and the guard on the sentence
        /// re-applied the same cast, so it could not notice. Anything that names these thresholds - the
        /// copy here and the coordinator's log - renders them through this.
        /// </summary>
        public static string Duration(TimeSpan span)
        {
            double seconds = span.TotalSeconds;
            if (seconds >= 60 && seconds % 60 == 0)
            {
                long minutes = (long)(seconds / 60);
                return minutes + (minutes == 1 ? " minute" : " minutes");
            }
            if (seconds % 1 == 0)
            {
                long whole = (long)seconds;
                return whole + (whole == 1 ? " second" : " seconds");
            }
            return seconds.ToString("0.###", CultureInfo.InvariantCulture) + " seconds";
        }
    }

    /// <summary>
    /// MOCK (#225; never merges): the options the ribbon's mock timer reads from %TEMP%\mbix-mock-live.txt. Null
    /// means the mock's own default. Written and read on Excel's UI thread only.
    /// </summary>
    public static class StudyMockLive
    {
        public static string RunningImage;
        public static string ShowRibbonImage;
        public static string ShowRibbonLabel;

        // MOCK (#225, stage 4 of 2026-12-09; never merges): what the fourth review's answers send to the pictures.
        /// <summary>SF2: setup failed once this session and an automatic retry is running now.</summary>
        public static bool FailedBefore;
        /// <summary>SF4: the shorter refused-save lines.</summary>
        public static bool ShortLines;
        /// <summary>#237 S3: Supabase's arrangement, the number after the title over a bare bar.</summary>
        public static bool SupabaseLayout;
        /// <summary>MF1 (a): the data was withheld, so the local tables hold no rows.</summary>
        public static bool NoData;
        /// <summary>#263 option 1: Show mbiX add-in posts its hide and reveal to the UI queue. On unless "defer=0".</summary>
        public static bool DeferReveal = true;

        // MOCK (#225, stage 4 of 2026-12-09; never merges): what the fifth review's answers send to the pictures.
        /// <summary>SF1 (a): "failed" or "offline" draws the Subscription button as that check would, with no entitlement.</summary>
        public static string Licence;
        /// <summary>SF2: the error a lane stopped by setup ends with; "none" leaves it empty.</summary>
        public static string StopCause;
        /// <summary>SF3: the cause line's own tooltip, naming the folder the short storage lines drop.</summary>
        public static bool CauseTip;
        /// <summary>MF2 (#279 option 1): the empty-table notice where the rows would be, with NoData.</summary>
        public static bool EmptyNotice;
    }

    /// <summary>
    /// Office built-in images (imageMso). The downloaded icon set does not exist yet on the one run this
    /// group appears, so it cannot wear a downloaded icon (design reference R7: no icons_map entry).
    /// </summary>
    public static class SetupImages
    {
        // MOCK (#225; never merges): "running=..." in %TEMP%\mbix-mock-live.txt draws another image, for the owner's
        // three options of 2026-12-09.
        // MOCK (#225, #237; never merges): the owner chose both images from pictures on 2026-12-09 (#225 comment
        // 7542870012, #237 comment 7543080373): Synchronize while setup runs, WindowUnhide on "Show mbiX add-in".
        public static string Running => StudyMockLive.RunningImage ?? "Synchronize";
        public const string Retry = "Refresh";
        public static string ShowRibbon => StudyMockLive.ShowRibbonImage ?? "WindowUnhide";
        public const string Update = "RefreshAll";
    }

    /// <summary>What a click on the setup button does.</summary>
    public enum SetupButtonAction
    {
        /// <summary>The button is a status while setup runs; it is disabled.</summary>
        None,

        /// <summary>Run every required step that has not arrived (ruling 1: Retry only).</summary>
        Retry,

        /// <summary>MOCK (#225; never merges): show the rest of the ribbon and let the Setup group go.</summary>
        ShowRibbon,

        /// <summary>Run the update command, as btnCheckUpdates would (ruling 4B).</summary>
        InstallUpdate
    }

    /// <summary>
    /// Everything the setup group shows for one state. Value equality over all eight fields, as its sibling
    /// RibbonButtonView has, so "unchanged" is decided here once instead of field by field in the ribbon -
    /// which compared six of the eight in a file no test compiles.
    /// </summary>
    public readonly struct SetupGroupView : IEquatable<SetupGroupView>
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

        /// <summary>MOCK (#237; never merges): the third line, under the bar. Empty unless setup has run past
        /// the seventh second.</summary>
        public string NoteLine { get; }

        public SetupGroupView(
            bool groupVisible, bool keepRibbonHidden, RibbonButtonView button, string superTip,
            string imageMso, SetupButtonAction action, string statusLine, string detailLine,
            string noteLine = "")
        {
            GroupVisible = groupVisible;
            KeepRibbonHidden = keepRibbonHidden;
            Button = button;
            SuperTip = superTip;
            ImageMso = imageMso;
            Action = action;
            StatusLine = statusLine;
            DetailLine = detailLine;
            NoteLine = noteLine ?? string.Empty;
        }

        public static SetupGroupView Hidden { get; } = new SetupGroupView(
            false, false, new RibbonButtonView(SetupCopy.Running, SetupCopy.RunningScreenTip, false),
            SetupCopy.RunningSuperTip, SetupImages.Running, SetupButtonAction.None, string.Empty, string.Empty);

        public bool Equals(SetupGroupView other)
            => GroupVisible == other.GroupVisible
               && KeepRibbonHidden == other.KeepRibbonHidden
               && Button.Equals(other.Button)
               && string.Equals(SuperTip, other.SuperTip, StringComparison.Ordinal)
               && string.Equals(ImageMso, other.ImageMso, StringComparison.Ordinal)
               && Action == other.Action
               && string.Equals(StatusLine, other.StatusLine, StringComparison.Ordinal)
               && string.Equals(DetailLine, other.DetailLine, StringComparison.Ordinal)
               && string.Equals(NoteLine, other.NoteLine, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is SetupGroupView other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + GroupVisible.GetHashCode();
                h = h * 31 + KeepRibbonHidden.GetHashCode();
                h = h * 31 + Button.GetHashCode();
                h = h * 31 + (SuperTip?.GetHashCode() ?? 0);
                h = h * 31 + (ImageMso?.GetHashCode() ?? 0);
                h = h * 31 + Action.GetHashCode();
                h = h * 31 + (StatusLine?.GetHashCode() ?? 0);
                h = h * 31 + (DetailLine?.GetHashCode() ?? 0);
                h = h * 31 + (NoteLine?.GetHashCode() ?? 0);
                return h;
            }
        }

        public static bool operator ==(SetupGroupView a, SetupGroupView b) => a.Equals(b);
        public static bool operator !=(SetupGroupView a, SetupGroupView b) => !a.Equals(b);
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
                    statusLine: SetupCopy.UpdateStatus,
                    detailLine: SetupCopy.UpdateDetail);

            if (setup.Phase == SetupPhase.Failed)
            {
                string cause = SetupCopy.Cause(setup.Cause);
                return new SetupGroupView(
                    groupVisible: true, keepRibbonHidden: true,
                    // MOCK (#225; never merges): one button, "Show ribbon", from the first failure (7517001037).
                    button: new RibbonButtonView(SetupCopy.ShowRibbonButton, SetupCopy.ShowRibbonScreenTip, enabled: true),
                    superTip: SetupCopy.ShowRibbonSuperTip,
                    imageMso: SetupImages.ShowRibbon,
                    action: SetupButtonAction.ShowRibbon,
                    statusLine: SetupCopy.NotFinished,
                    detailLine: cause,
                    noteLine: string.Empty);
            }

            // Running. The bar is the status line and nowhere else: one bar on screen, always visible, never
            // behind a hover.
            // MOCK (#237; never merges): the words first, the bar under them, and the note under the bar from
            // the seventh second. Before it, the third line is empty, so the first two do not move when it comes.
            // MOCK (#237 S3; never merges): "layout=supabase" draws Supabase's upload-toast arrangement beside it,
            // the number after the title and the bar alone below (sonner-upload.tsx@86c813ec:42-52).
            string statusLine = StudyMockLive.SupabaseLayout
                ? SetupCopy.Preparing + " " + ProgressBarText.ClampPercent(setup.Percent) + "%"
                : SetupCopy.Preparing;
            string detailLine = StudyMockLive.SupabaseLayout
                ? ProgressBarText.Bar(setup.Percent)
                : ProgressBarText.Bracketed(setup.Percent);
            string noteLine = setup.Elapsed >= LongWaitAfter ? SetupCopy.LongWaitDetail : string.Empty;

            // MOCK (#225 SF2; never merges): the study's answer of 2026-12-09 (#225 comment 7548943118). Once setup
            // has failed this session, an automatic retry keeps "Show mbiX add-in" enabled, with its image, and the
            // lines show the attempt. Only the first attempt of a first run shows "Setting up...", disabled.
            if (StudyMockLive.FailedBefore)
                return new SetupGroupView(
                    groupVisible: true, keepRibbonHidden: true,
                    button: new RibbonButtonView(SetupCopy.ShowRibbonButton, SetupCopy.ShowRibbonScreenTip, enabled: true),
                    superTip: SetupCopy.ShowRibbonSuperTip,
                    imageMso: SetupImages.ShowRibbon,
                    action: SetupButtonAction.ShowRibbon,
                    statusLine: statusLine,
                    detailLine: detailLine,
                    noteLine: noteLine);

            return new SetupGroupView(
                groupVisible: true, keepRibbonHidden: true,
                button: new RibbonButtonView(SetupCopy.Running, SetupCopy.RunningScreenTip, enabled: false),
                superTip: SetupCopy.RunningSuperTip,
                imageMso: SetupImages.Running,
                action: SetupButtonAction.None,
                statusLine: statusLine,
                detailLine: detailLine,
                noteLine: noteLine);
        }
    }
}
