// RibbonButtonView.cs — PURE, dependency-free presentation logic for the License & Data ribbon
// buttons. It references NO VSTO/WinForms/COM/Infrastructure types (only System), so it can be
// file-linked into the net8 test projects exactly like IconButtonPolicy (IconDomain.cs). Decision
// 3-A/9-A: the "which label/screenTip/enabled for which state" logic lives here (testable); the
// command layer only adapts the AddinSnapshot into these primitives and pushes the result to COM.

using System;
using mbiXaddin.Core;          // IconSyncStatus (pure, linkable — lives in Infrastructure/Icon/IconDomain.cs)
using mbiXaddin.Core.Assets;   // AssetSyncStatus (same reason — Core/Assets/Assets.cs is net8-clean)

namespace mbiXaddin.Core.UI
{
    // ==============================================================================
    // Immutable render result for a ribbon button.
    // ==============================================================================

    /// <summary>
    /// The user-visible render result for a ribbon button. SuperTip is intentionally NOT part of
    /// this struct — it is cosmetic, verbose, and formatted at the command layer (dates, counts,
    /// device id). Value equality lets the applier skip COM writes when nothing changed (14-A).
    /// </summary>
    public readonly struct RibbonButtonView : IEquatable<RibbonButtonView>
    {
        public string Label { get; }
        public string ScreenTip { get; }
        public bool Enabled { get; }

        public RibbonButtonView(string label, string screenTip, bool enabled)
        {
            Label = label;
            ScreenTip = screenTip;
            Enabled = enabled;
        }

        public bool Equals(RibbonButtonView other)
            => Enabled == other.Enabled
               && string.Equals(Label, other.Label, StringComparison.Ordinal)
               && string.Equals(ScreenTip, other.ScreenTip, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is RibbonButtonView o && Equals(o);

        public override int GetHashCode()
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + (Label?.GetHashCode() ?? 0);
                h = h * 31 + (ScreenTip?.GetHashCode() ?? 0);
                h = h * 31 + Enabled.GetHashCode();
                return h;
            }
        }
    }

    // ==============================================================================
    // Ribbon text length guard.
    // ==============================================================================

    /// <summary>
    /// Office ribbon controls reject a Label/ScreenTip/SuperTip longer than 1024 characters — the COM
    /// setter throws <see cref="ArgumentException"/> (E_INVALIDARG, "String length should not exceed
    /// 1024 characters."). SuperTips are built dynamically and can grow past that (e.g. the Data sync
    /// report expands with long entity keys), so every string that reaches a control is clamped through
    /// here first — a single, pure, testable chokepoint instead of trusting each builder to stay short.
    /// </summary>
    public static class RibbonText
    {
        /// <summary>Office ribbon Label/ScreenTip/SuperTip hard limit (in UTF-16 code units).</summary>
        public const int MaxLength = 1024;

        /// <summary>
        /// Returns <paramref name="text"/> unchanged when it is within <see cref="MaxLength"/>; otherwise
        /// truncates it to fit and appends an ellipsis, never splitting a surrogate pair (emoji) at the
        /// cut. The result is always &lt;= <see cref="MaxLength"/> code units, so the COM setter accepts it.
        /// </summary>
        public static string Clamp(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= MaxLength) return text;

            int cut = MaxLength - 1; // reserve one code unit for the ellipsis
            // If the boundary would leave a lone high surrogate, drop it too (keep valid UTF-16).
            if (cut > 0 && char.IsHighSurrogate(text[cut - 1])) cut--;
            return text.Substring(0, cut) + "…";
        }

        /// <summary>
        /// The line marker in a sheet's tooltip cell: two spaces, a bar, two spaces (#948). The add-in reads
        /// the sheets as published TSV, and Google writes a line break inside a cell as a space
        /// (<c>TsvParser</c>), so a cell cannot carry a real line break to Excel. Decided 2026-12-19 on #707
        /// as the permanent marker; the CodeLibrary <c>supertip</c> cells hold it.
        /// </summary>
        public const string LineMarker = "  |  ";

        /// <summary>
        /// Turns a tooltip read from a sheet into the text a ribbon control shows: the cell is split on
        /// <see cref="LineMarker"/>, each part trimmed, empty parts dropped, and the parts joined with a line
        /// break; then the result is clamped (<see cref="Clamp"/>), so the clamp counts the final text.
        /// A cell without the marker is only clamped, as before. Null and empty pass through.
        /// </summary>
        public static string SheetTip(string cell)
        {
            if (string.IsNullOrEmpty(cell)) return cell;
            if (cell.IndexOf(LineMarker, StringComparison.Ordinal) < 0) return Clamp(cell);

            var lines = new System.Collections.Generic.List<string>();
            foreach (var part in cell.Split(new[] { LineMarker }, StringSplitOptions.None))
            {
                string line = part.Trim();
                if (line.Length > 0) lines.Add(line);
            }
            return Clamp(string.Join(Environment.NewLine, lines));
        }
    }

    // ==============================================================================
    // The text progress bar.
    // ==============================================================================

    /// <summary>
    /// The one renderer for the add-in's text progress bar — <c>[■■■■□□□□□□] 40%</c>.
    ///
    /// <para>
    /// It was written twice, in <c>StatusBarService</c> and in <c>IconCommand</c>, with the same ten
    /// segments and the same two glyphs copied out by hand. Neither copy was tested, and neither could
    /// be: both sit in files that carry COM and cannot be linked into a test project. Pulling the
    /// arithmetic here makes it provable once and makes the two surfaces agree by construction rather
    /// than by coincidence.
    /// </para>
    /// </summary>
    public static class ProgressBarText
    {
        /// <summary>Ten segments, so one segment is exactly ten percent — no rounding to explain.</summary>
        public const int Segments = 10;

        public const char FilledGlyph = '■';
        public const char EmptyGlyph = '□';

        /// <summary>
        /// Percent forced into 0..100. A caller computing <c>done * 100 / total</c> against a stale total
        /// can hand over 137, and an unclamped bar would then be built with a negative empty count and
        /// throw inside a tooltip — a crash in the one control a first-run user can see.
        /// </summary>
        public static int ClampPercent(int percent)
            => percent < 0 ? 0 : (percent > 100 ? 100 : percent);

        /// <summary>The bar alone, no brackets and no number: always exactly <see cref="Segments"/> glyphs.</summary>
        public static string Bar(int percent)
        {
            int filled = ClampPercent(percent) / (100 / Segments);
            return new string(FilledGlyph, filled) + new string(EmptyGlyph, Segments - filled);
        }

        /// <summary>The bar as both surfaces render it: <c>[■■■■□□□□□□] 40%</c>.</summary>
        public static string Bracketed(int percent)
            => "[" + Bar(percent) + "] " + ClampPercent(percent) + "%";
    }

    // ==============================================================================
    // Centralized label strings (Decision 4-A).
    // ==============================================================================

    /// <summary>
    /// License-button labels. IMPORTANT: every value here is ALSO a key into the icon manifest's
    /// StateIcons map (icons_map.json) — IconService selects the icon by the control's current
    /// Label. Adding/renaming a label WITHOUT a matching StateIcons entry silently falls back to
    /// the control's default icon. Keep the two in sync. Active tiers use the tier name
    /// (Free / Standard / Premium / Admin) as the label, so those tier names are ALSO StateIcons keys.
    /// </summary>
    public static class LicenseLabels
    {
        // Every state has its OWN label (no two states share one) so each maps to a distinct icon.
        public const string Locked = "License Locked";            // blocked by a required add-in update
        public const string Checking = "Checking License...";     // pending / verifying
        public const string RetryVerification = "Retry Verification"; // online, verify failed, no entitlement
        public const string Offline = "Offline";                  // offline, no usable entitlement
        public const string Expired = "Expired";
        public const string Suspended = "Suspended";
        public const string Subscribe = "Subscribe";              // not registered
        // Active tiers: verified shows the tier name alone (Free/Standard/Premium/Admin); grace and
        // last-known append a distinct suffix so each active trust-level is its own label/icon.
        public const string GraceSuffix = " (Grace)";
        public const string UnverifiedSuffix = " (Unverified)";
    }

    /// <summary>
    /// Data-button labels. Same StateIcons contract as <see cref="LicenseLabels"/>: each value is a
    /// StateIcons key in icons_map.json.
    /// </summary>
    public static class DataLabels
    {
        // Every state has its OWN label (no two states share one) so each maps to a distinct icon.
        // ── Busy / disabled ──
        public const string Locked = "Data Locked";            // blocked by a required add-in update
        public const string Loading = "Loading Data...";       // boot initializing (data lane not ready)
        public const string Syncing = "Syncing Data...";       // a sync is running
        // ── Offline ──
        public const string NoData = "No Data";                // offline AND no local data (first-time)
        public const string Offline = "Offline";               // offline, synced earlier THIS session
        public const string Frozen = "Frozen";                 // offline, cached from a PREVIOUS session
        // ── Online ──
        public const string SyncFailed = "Sync Failed";
        public const string Updated = "Data Updated";          // fresh data pulled from the server
        public const string NoChanges = "No Changes";          // everything already current
        public const string LimitedAccess = "Limited Access";  // all sources blocked (plan/region/teaser)
        public const string Synchronized = "Synchronized";     // generic successful sync
        // "Current Data", NOT "Up to Date". Labels are also StateIcons keys, so two states sharing a
        // label share an icon entry and cannot be told apart. UpdateLabels.UpToDate already owns the
        // phrase, and the icon vocabulary honours that rule on purpose — IconLabels reads "Latest Icon
        // Set" for the same reason. The Data button was the one that broke it, so a user could see
        // "Up to Date" on the Update button and "Up to Date" on the Data button meaning two unrelated
        // things: the binary was server-verified, versus the rows were unchanged and not due a re-check.
        public const string NotDue = "Current Data";           // unchanged AND schedule (SyncFreq) not elapsed
        public const string Deferred = "Deferred";             // couldn't reach some sources yet (no URL available)
        public const string Ready = "Ready";                   // cached data present, no sync yet this session
        public const string AwaitingSync = "Awaiting Sync";    // connected, no data yet, sync pending
        public const string AwaitingLicense = "Awaiting License"; // tier unknown — sync withheld, cache intact
    }

    // ==============================================================================
    // License button — pure state machine.
    // ==============================================================================

    /// <summary>
    /// Maps the license-lane facts to a <see cref="RibbonButtonView"/>. The label is derived ONLY
    /// from license-lane facts (never the global boot-busy flag), which is the root fix for the
    /// startup label-freeze bug: the tier shows the moment the license verdict lands, even while the
    /// data lane is still syncing.
    /// </summary>
    public static class LicenseButtonView
    {
        /// <summary>
        /// The licence button's view from one snapshot: the one mapping of the snapshot's licence facts, which the ribbon's
        /// licence button and the window's account button (B2, #807) both read, so the two never word a plan differently.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="snap"/> is null.</exception>
        public static RibbonButtonView Of(AddinSnapshot snap)
        {
            if (snap == null) throw new ArgumentNullException(nameof(snap));
            var user = snap.User ?? new Licensing.UserProfile();
            var status = snap.LicenseCheck.Status;
            return From(
                blocked: snap.IsBlockedByRequiredUpdate,
                pending: snap.IsLicensePending,
                online: snap.IsOnline,
                licenseActive: snap.IsLicenseActive,
                verified: status == LicenseSyncStatus.Succeeded,
                grace: status == LicenseSyncStatus.CachedGrace,
                failed: status == LicenseSyncStatus.Failed,
                suspended: user.Status == Licensing.LicenseStatus.Suspended,
                expired: user.Status == Licensing.LicenseStatus.Expired,
                tierName: user.Tier.ToString(),
                registeredName: user.RegisteredName,
                enabled: snap.CanUseLicense);
        }

        /// <param name="blocked">A required add-in update is blocking the whole UI.</param>
        /// <param name="pending">License lane is still determining its first result (see AddinSnapshot.IsLicensePending).</param>
        /// <param name="online">Connectivity is Online.</param>
        /// <param name="licenseActive">The current profile is active/valid right now.</param>
        /// <param name="verified">Last check was a live server success (LicenseCheck.Status == Succeeded).</param>
        /// <param name="grace">Active via the signed OFFLINE entitlement proof (LicenseCheck.Status == CachedGrace).</param>
        /// <param name="failed">Last check failed (LicenseCheck.Status == Failed).</param>
        /// <param name="suspended">The current profile's status is Suspended.</param>
        /// <param name="expired">The current profile's status is Expired.</param>
        /// <param name="tierName">Tier name (used as the label AND a StateIcons key) when active.</param>
        /// <param name="registeredName">Registered account name (screen tip only).</param>
        /// <param name="enabled">Precomputed enable gate (AddinSnapshot.CanUseLicense).</param>
        public static RibbonButtonView From(
            bool blocked,
            bool pending,
            bool online,
            bool licenseActive,
            bool verified,
            bool grace,
            bool failed,
            bool suspended,
            bool expired,
            string tierName,
            string registeredName,
            bool enabled)
        {
            string label;
            string screenTip;

            if (blocked)
            {
                // Required update hard-locks everything; never show a (misleading) tier here.
                label = LicenseLabels.Locked;
                screenTip = RequiredUpdateCopy.ButtonTip;
            }
            else if (pending)
            {
                // Check running, or connectivity/first result not yet known.
                label = LicenseLabels.Checking;
                screenTip = "Verifying your license...";
            }
            else if (licenseActive)
            {
                // Active entitlement: the tier name is the label. Verified shows the tier ALONE; grace
                // and last-known append a distinct suffix so each active trust-level is its own label
                // (and icon), and the screen tip is HONEST about HOW we know it. Checked BEFORE the
                // offline branch so grace/last-known still show the tier when offline.
                string tier = string.IsNullOrEmpty(tierName) ? LicenseLabels.Subscribe : tierName;
                if (verified)
                {
                    label = tier;
                    screenTip = "Licensed: " + registeredName;
                }
                else if (grace)
                {
                    label = tier + LicenseLabels.GraceSuffix;
                    screenTip = "Licensed (offline, pending verification): " + registeredName;
                }
                else
                {
                    label = tier + LicenseLabels.UnverifiedSuffix;
                    screenTip = "Licensed (last known — re-check failed): " + registeredName;
                }
            }
            else if (verified && suspended)
            {
                // Only trust Suspended/Expired when the server actually confirmed it this session.
                label = LicenseLabels.Suspended;
                screenTip = "Account Suspended";
            }
            else if (verified && expired)
            {
                label = LicenseLabels.Expired;
                screenTip = "Subscription Ended";
            }
            else if (failed && online)
            {
                // Online but verification failed and no usable entitlement — this is "could not verify",
                // NOT "not registered".
                label = LicenseLabels.RetryVerification;
                screenTip = "Verification failed — click to retry";
            }
            else if (!online)
            {
                label = LicenseLabels.Offline;
                screenTip = "Offline — reconnect to verify";
            }
            else
            {
                label = LicenseLabels.Subscribe;
                screenTip = "Activation Required";
            }

            return new RibbonButtonView(label, screenTip, enabled);
        }
    }

    /// <summary>
    /// Who the window's account button (B2, #807) shows as signed in: the licence's registered name, and as the plan the
    /// same label the ribbon's licence button shows (<see cref="LicenseButtonView.Of"/>), so the window says nothing the
    /// ribbon does not. Nobody is signed in while the licence holds no registration (its status None): the button then
    /// shows the product's mark and name (the window study's B2 row).
    /// </summary>
    public static class LicenseAccountLine
    {
        /// <summary>Reads the account from <paramref name="snap"/>.</summary>
        /// <param name="snap">The add-in's state now, or null before there is one.</param>
        /// <param name="name">The registered name, or null where nobody is signed in.</param>
        /// <param name="plan">The licence button's label, or null where nobody is signed in.</param>
        /// <returns>Whether someone is signed in.</returns>
        public static bool TryRead(AddinSnapshot snap, out string name, out string plan)
        {
            name = null;
            plan = null;
            Licensing.UserProfile user = snap?.User;
            if (user == null || user.Status == Licensing.LicenseStatus.None) return false;
            name = user.RegisteredName;
            plan = LicenseButtonView.Of(snap).Label;
            return true;
        }
    }

    // ==============================================================================
    // Data button — pure state machine.
    // ==============================================================================

    /// <summary>
    /// A dependency-free projection of SyncManager.SyncReport — just the fields the data button
    /// needs to pick its screen tip. Keeps DataButtonView linkable (SyncReport lives in the
    /// non-linkable Infrastructure layer).
    /// </summary>
    public readonly struct DataReportSummary
    {
        public bool HasReport { get; }
        public bool IsAborted { get; }
        public int Passed { get; }
        public int Failed { get; }
        public int Teasers { get; }
        public int SourcesSynced { get; }
        public int SourcesUnchanged { get; }
        public int SourcesBlocked { get; }
        public int SourcesNotDue { get; }
        public int SourcesDeferred { get; }

        /// <summary>
        /// The run deliberately ingested nothing because the licence tier was unknown. Cached data is
        /// untouched — this is a withheld run, not a failed one, and must never render as a failure.
        /// </summary>
        public bool SyncWithheld { get; }

        // sourcesNotDue/sourcesDeferred/syncWithheld are optional (default 0/false) so existing callers keep compiling.
        public DataReportSummary(
            bool hasReport, bool isAborted, int passed, int failed,
            int teasers, int sourcesSynced, int sourcesUnchanged, int sourcesBlocked,
            int sourcesNotDue = 0, int sourcesDeferred = 0, bool syncWithheld = false)
        {
            HasReport = hasReport;
            IsAborted = isAborted;
            Passed = passed;
            Failed = failed;
            Teasers = teasers;
            SourcesSynced = sourcesSynced;
            SourcesUnchanged = sourcesUnchanged;
            SourcesBlocked = sourcesBlocked;
            SourcesNotDue = sourcesNotDue;
            SourcesDeferred = sourcesDeferred;
            SyncWithheld = syncWithheld;
        }

        /// <summary>No report available (no sync completed yet this session).</summary>
        public static DataReportSummary None
            => new DataReportSummary(false, false, 0, 0, 0, 0, 0, 0, 0, 0, false);
    }

    /// <summary>
    /// Maps the data-lane facts to a <see cref="RibbonButtonView"/>. The label already gates on the
    /// DATA lane only (dataReady), so — unlike the license button before the fix — it never froze on
    /// the global boot flag. This just centralizes and makes that logic testable (3-A).
    /// </summary>
    public static class DataButtonView
    {
        /// <param name="blocked">A required add-in update is blocking the whole UI.</param>
        /// <param name="dataReady">The data lane finished its first boot pass.</param>
        /// <param name="running">A data sync is currently running.</param>
        /// <param name="online">Connectivity is Online.</param>
        /// <param name="failed">The last data sync ended in Failed state.</param>
        /// <param name="hasLocalData">The local database holds at least one data table.</param>
        /// <param name="report">Projection of the last sync report (or None).</param>
        public static RibbonButtonView From(
            bool blocked,
            bool dataReady,
            bool running,
            bool online,
            bool failed,
            bool hasLocalData,
            DataReportSummary report)
        {
            // Disabled/busy states first (order matters — blocked/boot/running win over connectivity).
            if (blocked)
                return new RibbonButtonView(DataLabels.Locked, RequiredUpdateCopy.ButtonTip, false);
            if (!dataReady)
                return new RibbonButtonView(DataLabels.Loading, "System Initializing", false);
            if (running)
                return new RibbonButtonView(DataLabels.Syncing, "Synchronization in Progress", false);

            // The last run was WITHHELD: the licence tier was unknown, so nothing new was ingested and
            // nothing was removed. Ranked above connectivity deliberately — a withheld report can only be
            // produced by a run that was ONLINE (the offline path returns before the trust gate), so if
            // the connection has since dropped, "Connection Lost" would blame the wrong thing and hide
            // the one fact that explains the missing data. Enabled: the click IS the retry, because the
            // manual path re-checks the licence before syncing.
            if (report.HasReport && report.SyncWithheld)
                return new RibbonButtonView(
                    DataLabels.AwaitingLicense,
                    hasLocalData ? "Showing cached data — licence not confirmed"
                                 : "No data yet — the sync waits for the licence",
                    true);

            // Offline: No Data (no cache) / Offline (synced this session) / Frozen (stale cache).
            if (!online)
            {
                if (!hasLocalData)
                    return new RibbonButtonView(DataLabels.NoData, "No Connection & No Data", true);
                if (report.HasReport)
                    return new RibbonButtonView(DataLabels.Offline, "Connection Lost", true);
                return new RibbonButtonView(DataLabels.Frozen, "Using Cached Data", true);
            }

            // Online sub-states — each outcome gets its OWN label.
            if (failed)
                return new RibbonButtonView(DataLabels.SyncFailed, "Last sync failed — click to retry", true);
            if (report.HasReport)
            {
                var outcome = ReportView(report);
                return new RibbonButtonView(outcome.Label, outcome.ScreenTip, true);
            }
            if (hasLocalData)
                return new RibbonButtonView(DataLabels.Ready, "Cached data — click to sync", true);
            return new RibbonButtonView(DataLabels.AwaitingSync, "Connected — preparing to sync", true);
        }

        /// <summary>Maps a completed-sync report to its OWN (label, screen tip) — one per outcome.</summary>
        public static (string Label, string ScreenTip) ReportView(DataReportSummary r)
        {
            if (r.IsAborted)
                return (DataLabels.SyncFailed, "Sync Aborted");

            // Defensive: entity failures normally surface as DataSync.Status = Failed (handled above),
            // but never mislabel a failed run as a success here.
            if (r.Failed > 0)
                return (DataLabels.SyncFailed, r.Passed > 0 ? "Partial — " + r.Failed + " failed" : "Sync Failed");

            // No fresh rows because every eligible source was blocked (plan/region) or is a teaser (D-2).
            if ((r.Teasers > 0 || r.SourcesBlocked > 0) && r.SourcesSynced == 0)
                return (DataLabels.LimitedAccess, "Some sources need a higher plan or your region");

            if (r.SourcesSynced > 0)
                return (DataLabels.Updated, "Data refreshed from the server");

            // Nothing fresh was pulled — surface the SPECIFIC reason instead of a blanket "No Changes":
            // a deferred source (couldn't fetch) is NOT the same as a verified-unchanged one.
            if (r.SourcesDeferred > 0)
                return (DataLabels.Deferred, "Couldn't reach some sources yet — will retry");

            if (r.SourcesUnchanged > 0)
                return (DataLabels.NoChanges, "Already current — nothing changed");

            if (r.SourcesNotDue > 0)
                return (DataLabels.NotDue, "Up to date — next check is scheduled later");

            return (DataLabels.Synchronized, "Synchronized");
        }
    }

    // ==============================================================================
    // Update button — centralized labels + pure state machine.
    // ==============================================================================

    /// <summary>
    /// Update-button labels. Each value is ALSO a StateIcons key in icons_map.json (see LicenseLabels).
    /// </summary>
    public static class UpdateLabels
    {
        // Every state has its OWN label (no two states share one) so each maps to a distinct icon.
        public const string Synchronizing = "Checking Updates...";  // boot check / verifying
        public const string Installing = "Installing Update...";
        public const string RestartExcel = "Restart Excel";
        public const string BackgroundReady = "Update Ready";
        public const string Offline = "Updates Offline";            // no network — cannot check
        public const string CheckForUpdates = "Check for Updates";  // online, not verified yet (CTA)
        public const string Error = "Update Check Failed";
        public const string Critical = "Critical Update";
        public const string Available = "Update Available";
        public const string UpToDate = "Up to Date";
    }

    /// <summary>
    /// Copy for the mandatory-update task pane (SimpleUpdateView). It lives HERE, beside
    /// <see cref="UpdateLabels"/>, for one reason: on a required update every ribbon control is
    /// disabled except btnCheckUpdates, so the panel's instruction has to name that button exactly.
    /// It used to spell the name out ("Install Update") while the button actually read
    /// "Critical Update" — the panel pointed at a control that does not exist. Composing the
    /// sentence from the constant makes the two impossible to drift apart.
    /// <para>
    /// Being here also makes the copy testable: the view itself is WinForms and cannot be linked
    /// into the net8 test projects, and this path has never run in production (isRequired has been
    /// false in every manifest ever published), so nothing else would have caught the mismatch.
    /// </para>
    /// </summary>
    public static class RequiredUpdateCopy
    {
        /// <summary>
        /// The screen tip the License, Data and Icons buttons, and each module's button, show while a required update
        /// disables them (design 2.5.5, row 3): one constant, so they say the same thing. The Assets button says its own
        /// words (AssetButtonView.Locked); whether it takes these is the owner's call (#297).
        /// </summary>
        public const string ButtonTip = "Locked — update the add-in first";

        /// <summary>
        /// The panel heading — the SAME words as the button, deliberately. A required update and a
        /// "Critical Update" are one state (<c>UpdatePhaseResolver</c> maps isUpdateRequired straight
        /// to <see cref="UpdateButtonPhase.CriticalUpdate"/>), and it used to be called "Update
        /// Required" here and "Critical Update" on the ribbon — two names for one thing, both on
        /// screen at once. Repeating the label in the heading and the instruction is what lets the
        /// user match the panel to the one control still enabled.
        /// </summary>
        public static string Title => UpdateLabels.Critical;

        /// <summary>
        /// Why the entire ribbon is greyed out. This is the panel's reason to exist, so it is ALWAYS
        /// shown — see <see cref="Details"/>.
        /// </summary>
        public const string LockExplanation =
            "Every feature stays disabled until this update is installed.";

        /// <summary>Names the one control still enabled — never hard-coded, always the live label.</summary>
        public static string Instruction => "Click '" + UpdateLabels.Critical + "' in the Ribbon to continue";

        /// <summary>
        /// The details block. Was <c>releaseNotes ?? LockExplanation</c>, which showed the explanation
        /// only when the notes were MISSING — and the release pipeline always publishes notes, so the
        /// one sentence explaining the lock would never have reached a user. The explanation now leads
        /// and the notes are appended.
        /// </summary>
        public static string Details(string releaseNotes)
            => string.IsNullOrWhiteSpace(releaseNotes)
                ? LockExplanation
                : LockExplanation + Environment.NewLine + Environment.NewLine + releaseNotes;

        // ── Field labels for the status-sheet layout ───────────────────────────────────────────────
        //
        // The pane now states the versions as labelled rows instead of one sentence. "Installed" is
        // the only genuinely new information on the screen: a locked-out user could previously see
        // what was coming but not what they had, so a one-patch bump and a year-behind install looked
        // identical.

        public const string FieldInstalled = "Installed";
        public const string FieldAvailable = "Available";

        /// <summary>Stored already uppercase on purpose — ToUpper() at runtime is culture-sensitive.</summary>
        public const string SectionWhatsNew = "WHAT'S NEW";

        /// <summary>
        /// Just the server's release notes, or empty when it sent none.
        /// <para>
        /// The status sheet shows <see cref="LockExplanation"/> in its own labelled row, so rendering
        /// <see cref="Details"/> underneath would print that sentence twice. This is the honest way to
        /// ask for the notes alone — deriving them by subtracting the explanation back out of
        /// Details() would silently break the day either string changes.
        /// </para>
        /// </summary>
        public static string Notes(string releaseNotes)
            => string.IsNullOrWhiteSpace(releaseNotes) ? string.Empty : releaseNotes.Trim();

        /// <summary>True when the server sent notes worth giving a section to.</summary>
        public static bool HasNotes(string releaseNotes) => Notes(releaseNotes).Length > 0;

        // ── The install button ─────────────────────────────────────────────────────────────────────
        //
        // The pane now installs directly instead of directing the user to the ribbon. Note the irony
        // this closes: "Install Update" was the wording that broke this panel originally, because it
        // named a control that did not exist. It exists now, and this is its label.

        public const string NoLongerRequired = "The update is no longer required. You can continue working and use the ribbon to check for updates.";
        public static string OptionalTitle(UpdateStatus status)
            => status == UpdateStatus.UpToDate ? UpdateLabels.UpToDate
                : status == UpdateStatus.RequirementWithdrawn ? UpdateLabels.CheckForUpdates
                : status == UpdateStatus.BackgroundReady ? UpdateLabels.BackgroundReady
                : status == UpdateStatus.RestartRequired ? UpdateLabels.RestartExcel
                : UpdateLabels.Available;

        public const string ButtonInstall = "Install Update";
        public const string ButtonInstalling = "Installing…";
        public const string RestartInstructions =
            "Save your work, close all Excel windows when you are ready, then reopen Excel to finish updating.";

        public static RibbonButtonView InstallButton(UpdateStatus status, bool executing)
        {
            if (status == UpdateStatus.RestartRequired || status == UpdateStatus.BackgroundReady)
                return new RibbonButtonView(UpdateLabels.RestartExcel, RestartInstructions, false);
            if (status == UpdateStatus.UpToDate)
                return new RibbonButtonView(UpdateLabels.UpToDate, "", false);
            bool busy = executing || status == UpdateStatus.Installing || status == UpdateStatus.Checking;
            return new RibbonButtonView(busy ? ButtonInstalling : ButtonInstall, "", !busy);
        }
    }

    /// <summary>
    /// Coarse presentation phase for the Update button, computed by UpdateCommand from the snapshot.
    /// Kept separate from UpdateStatus so this view was net8-linkable while UpdateStatus lived in
    /// AddinState.cs, which could not then be linked; UpdateStatus is now in Core/Updates/UpdateDomain.cs.
    /// NOTE: NotChecked (Idle, online, ready) is DISTINCT from UpToDate (a real
    /// server-verified no-update) — the button must never claim "Up to Date" without a verification.
    /// </summary>
    public enum UpdateButtonPhase
    {
        Synchronizing,
        Installing,
        RestartRequired,
        Offline,
        Error,
        CriticalUpdate,
        UpdateAvailable,
        UpToDate,
        NotChecked,
        BackgroundReady
    }

    /// <summary>Maps an UpdateButtonPhase to a RibbonButtonView. SuperTip stays command-side.</summary>
    public static class UpdateButtonView
    {
        public static RibbonButtonView From(UpdateButtonPhase phase, string newVersion, bool enabled)
        {
            string label;
            string screenTip;

            switch (phase)
            {
                case UpdateButtonPhase.Synchronizing:
                    label = UpdateLabels.Synchronizing; screenTip = "Checking the update server"; break;
                case UpdateButtonPhase.Installing:
                    label = UpdateLabels.Installing; screenTip = "Downloading and installing the update"; break;
                case UpdateButtonPhase.RestartRequired:
                    label = UpdateLabels.RestartExcel; screenTip = "How to finish updating Excel safely"; break;
                case UpdateButtonPhase.BackgroundReady:
                    return new RibbonButtonView(UpdateLabels.BackgroundReady,
                        "The update takes effect the next time you open Excel.", false);
                case UpdateButtonPhase.Offline:
                    label = UpdateLabels.Offline; screenTip = "Offline — can't check for updates"; break;
                case UpdateButtonPhase.Error:
                    label = UpdateLabels.Error; screenTip = "Update check failed — click to retry"; break;
                case UpdateButtonPhase.CriticalUpdate:
                    label = UpdateLabels.Critical; screenTip = "Action Required: Critical Update"; break;
                case UpdateButtonPhase.UpdateAvailable:
                    label = UpdateLabels.Available; screenTip = "New Version Available: v" + newVersion; break;
                case UpdateButtonPhase.UpToDate:
                    label = UpdateLabels.UpToDate; screenTip = "Add-in Up to Date"; break;
                case UpdateButtonPhase.NotChecked:
                default:
                    // Idle while online/ready: no verification yet this session — invite a check,
                    // never claim "Up to Date".
                    label = UpdateLabels.CheckForUpdates; screenTip = "Not verified yet — click to check"; break;
            }

            return new RibbonButtonView(label, screenTip, enabled);
        }
    }

    /// <summary>
    /// Resolves the coarse Update-button phase from the relevant snapshot fields (review 13A).
    /// UpdateCommand.RefreshUi used to inline this priority ladder behind a live RibbonButton, so it
    /// was untestable; it lives here next to UpdateButtonPhase/UpdateButtonView (the Update button's
    /// other presentation pieces) and is unit-tested. UpdateButtonView.From then maps the phase to a label.
    /// </summary>
    public static class UpdatePhaseResolver
    {
        /// <summary>
        /// Priority ladder: Installing &gt; Synchronizing (not-ready or checking) &gt; RestartRequired/BackgroundReady &gt;
        /// Offline &gt; Error &gt; UpdateAvailable/Critical &gt; UpToDate &gt; NotChecked. Order matters —
        /// e.g. an in-progress install must win over an offline connection.
        /// </summary>
        public static UpdateButtonPhase Resolve(UpdateStatus updateState, bool isUpdateReady, bool isOnline, bool isUpdateRequired)
        {
            if (updateState == UpdateStatus.Installing)
                return UpdateButtonPhase.Installing;
            if (!isUpdateReady || updateState == UpdateStatus.Checking)
                return UpdateButtonPhase.Synchronizing;
            if (updateState == UpdateStatus.RestartRequired)
                return UpdateButtonPhase.RestartRequired;
            if (updateState == UpdateStatus.BackgroundReady)
                return UpdateButtonPhase.BackgroundReady;
            if (!isOnline)
                return UpdateButtonPhase.Offline;
            if (updateState == UpdateStatus.Error)
                return UpdateButtonPhase.Error;
            if (updateState == UpdateStatus.UpdateAvailable)
                return isUpdateRequired ? UpdateButtonPhase.CriticalUpdate : UpdateButtonPhase.UpdateAvailable;
            if (updateState == UpdateStatus.UpToDate)
                return UpdateButtonPhase.UpToDate;
            return UpdateButtonPhase.NotChecked;
        }
    }

    // ==============================================================================
    // Icon button — centralized labels + pure state machine.
    // ==============================================================================

    /// <summary>
    /// Icon-button labels. Each value is ALSO a StateIcons key in icons_map.json (keep in sync).
    /// Wording rules (agreed with owner): every label carries "Icon(s)" so the control is clearly the
    /// icons button; full words (Synchronize, not Sync) on the idle CTA; and no collision with other
    /// buttons (the Update button owns "Up to Date", so the current-icons state reads "Latest Icon Set").
    /// </summary>
    public static class IconLabels
    {
        // Every state has its OWN label (no two states share one) so each maps to a distinct icon.
        public const string Locked = "Icons Locked";        // blocked by a required add-in update
        public const string Checking = "Checking Icons...";
        public const string Syncing = "Downloading Icons...";
        public const string Offline = "Offline Icons";      // no network at all
        public const string Cached = "Cached Icons";        // online but the repository was unreachable
        public const string Error = "Icon Sync Failed";
        public const string Succeeded = "Icons Updated";
        public const string UpToDate = "Latest Icon Set";
        public const string Idle = "Synchronize Icons";

        // NOTE: there is deliberately no first-run caption here any more. During a first run this button
        // used to stand in for the whole add-in ("Setting Up mbiX... [■■□□□□□□□□] 20%"); setup now has its
        // own ribbon group (grpFirstRunSetup, issue #30), and this button is only the icon lane's button.
        // The setup words live in SetupCopy (FirstRunSetupView.cs).
    }

    /// <summary>
    /// Maps the icon-sync facts to a RibbonButtonView. Reuses the existing IconSyncStatus enum and (for
    /// Enabled) IconButtonPolicy. Cached is honest: cached icons are shown but were not server-verified
    /// this attempt (offline / repository unreachable / first boot). SuperTip stays command-side.
    /// </summary>
    public static class IconButtonView
    {
        /// <param name="connectivity">
        /// The full connectivity fact, NOT a bool. This took an <c>isOnline</c> flag derived from
        /// <c>Connectivity == Online</c>, which silently folded "nobody has looked yet" (Unknown) in
        /// with "confirmed unreachable" (Offline) — so between ribbon load and the first probe an online
        /// machine was told "Offline Icons". Tolerable when the rest of the ribbon contradicted it;
        /// not tolerable once this button became the only control on screen during a first run.
        /// </param>
        public static RibbonButtonView From(
            IconSyncStatus state,
            bool blocked,
            ConnectivityStatus connectivity,
            bool enabled,
            int percent,
            string displayVersion)
        {
            // Only a CONFIRMED offline machine gets the offline message. Unknown and Checking fall
            // through to the state-based labels below, which say "Synchronize Icons" — accurate, because
            // that is exactly what the button will do once the probe lands.
            bool isOnline = connectivity != ConnectivityStatus.Offline;

            string label;
            string screenTip;

            if (blocked)
            {
                // A required add-in update blocks the whole ribbon (parity with License/Data).
                label = IconLabels.Locked; screenTip = RequiredUpdateCopy.ButtonTip;
            }
            else if (state == IconSyncStatus.Checking)
            {
                label = IconLabels.Checking; screenTip = "Checking for Icon Updates";
            }
            else if (state == IconSyncStatus.Syncing)
            {
                label = IconLabels.Syncing; screenTip = "Downloading Icons — " + percent + "%";
            }
            else if (!isOnline)
            {
                // No network at all — distinct from the online-but-unreachable Cached state below.
                label = IconLabels.Offline; screenTip = "Offline — showing cached icons";
            }
            else if (state == IconSyncStatus.Cached)
            {
                // Online but the repository was not verified this attempt.
                label = IconLabels.Cached; screenTip = "Using cached icons — repository not verified";
            }
            else if (state == IconSyncStatus.Error)
            {
                label = IconLabels.Error; screenTip = "Icon sync failed — click to retry";
            }
            else if (state == IconSyncStatus.Succeeded)
            {
                label = IconLabels.Succeeded; screenTip = "New Icons Applied — v." + displayVersion;
            }
            else if (state == IconSyncStatus.UpToDate)
            {
                label = IconLabels.UpToDate; screenTip = "Latest icon set — v." + displayVersion;
            }
            else // Idle
            {
                label = IconLabels.Idle; screenTip = "Not checked this session — click to sync";
            }

            return new RibbonButtonView(label, screenTip, enabled);
        }
    }

    // ════════════════════════════════════════════════════════════════════════════════════════════════
    // Assets button (btnSyncAssets)
    // ════════════════════════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// StateIcons keys for mnuNotifications. STATE NAMES, not labels: the label is deliberately fixed so
    /// the ribbon group never re-flows under the user's pointer, which leaves the icon carrying the
    /// state — and StateIcons normally keys off the label. icons_map.json is the one place that says
    /// which file each state uses; this only names the states.
    /// </summary>
    public static class NotificationStates
    {
        public const string Idle = "idle";
        public const string Pending = "pending";
        public const string Error = "error";
    }

    /// <summary>
    /// StateIcons keys for btnSyncAssets. STATE NAMES, not labels: the captions carry a count
    /// ("3 Assets Updated"), so no fixed label exists for the icon engine to match on. icons_map.json
    /// keys its StateIcons by these exact strings.
    /// </summary>
    public static class AssetStates
    {
        public const string Locked = "locked";
        public const string Initializing = "initializing";
        public const string Unprovisioned = "unprovisioned";
        public const string Ready = "ready";
        public const string Checking = "checking";
        public const string Updated = "updated";
        public const string UpToDate = "uptodate";
        public const string Offline = "offline";
        public const string Failed = "failed";
    }

    /// <summary>Everything the Assets button should show for one state.</summary>
    public readonly struct AssetButtonState
    {
        public RibbonButtonView View { get; }
        public string SuperTip { get; }
        public string IconState { get; }

        public AssetButtonState(RibbonButtonView view, string superTip, string iconState)
        {
            View = view;
            SuperTip = superTip;
            IconState = iconState;
        }
    }

    /// <summary>
    /// The Assets button's captions as a pure function of outcome — no VSTO, no COM — so the wording
    /// and the singular/plural agreement are unit-testable without Excel, the way IconButtonView is.
    ///
    /// Nothing here says "data". The Data split-button in the same ribbon group already owns that word
    /// for the sync pipeline ("Syncing Data...", "Data Updated"), and two neighbouring buttons both
    /// reporting on "data" read as one feature misbehaving rather than two features working.
    /// </summary>
    public static class AssetButtonView
    {
        /// <summary>
        /// The whole button as a function of central state — the single entry point the command uses,
        /// mirroring IconButtonView.From. BRANCH ORDER IS THE SPECIFICATION: the required-update lock
        /// outranks everything (every other caption is enabled:true), then an in-flight check, then the
        /// outcome. Each branch returns a factory below, so Enabled is decided once, inside the state
        /// it belongs to, and no caller can hand back a locked-but-clickable button.
        /// </summary>
        public static AssetButtonState From(
            AssetSyncStatus status,
            bool blocked,
            string version,
            int downloaded = 0,
            int failed = 0,
            string error = null,
            bool ready = true)
        {
            if (blocked) return Locked();

            // The lane has not had its turn yet. Ranked directly under the update lock and above every
            // status, because the status at this point is necessarily Idle — which means "no check has
            // run yet" and renders as Ready/Get. That is technically true and practically misleading:
            // the button sat there enabled and inviting a click in the first seconds of a boot, before
            // its own lane had started. Disabled is the honest answer, and it is a per-lane latch, not
            // the global boot flag — this button still does not wait for data, icons or the licence.
            if (!ready) return Initializing();

            switch (status)
            {
                case AssetSyncStatus.Checking: return Checking();
                case AssetSyncStatus.Offline: return Offline(version);
                case AssetSyncStatus.Error: return CheckFailed(error, version);
                case AssetSyncStatus.UpToDate: return UpToDate(version);

                case AssetSyncStatus.Succeeded:
                    // A partial failure is still a Succeeded pass; the count decides which story wins,
                    // and the failure is the one the user needs to act on.
                    return failed > 0 ? Failed(failed) : Updated(downloaded, version);

                default: return Idle(version);
            }
        }

        /// <summary>"1 Asset" / "3 Assets" — the count with its noun agreeing.</summary>
        public static string Count(int n, string noun) => n == 1 ? "1 " + noun : n + " " + noun + "s";

        /// <summary>
        /// A required add-in update is in force. Outranks every other state, because all of them are
        /// enabled:true and would otherwise hand back a button the ribbon's sweep had just locked.
        /// </summary>
        public static AssetButtonState Locked() => new AssetButtonState(
            new RibbonButtonView("Assets Locked", "A required update must be installed first", enabled: false),
            "A required add-in update must be installed before asset actions are available.",
            AssetStates.Locked);

        /// <summary>
        /// The asset lane has not finished its first boot pass. Distinct from <see cref="Checking"/>:
        /// that one means a check is running, this one means it has not started.
        /// </summary>
        public static AssetButtonState Initializing() => new AssetButtonState(
            new RibbonButtonView("Loading Assets...", "Starting up", enabled: false),
            "The add-in is still starting. The reference files are checked once startup reaches them.",
            AssetStates.Initializing);

        /// <summary>Resting: provisioned at a version, or nothing fetched yet.</summary>
        public static AssetButtonState Idle(string localVersion)
        {
            bool provisioned = !string.IsNullOrEmpty(localVersion);

            return new AssetButtonState(
                new RibbonButtonView(
                    provisioned ? "Assets Ready" : "Get Assets",
                    provisioned ? "Check for newer asset files" : "Download the asset files",
                    enabled: true),
                provisioned
                    ? $"Reference files, version {localVersion}. These are fetched rather than installed, " +
                      "so they can be corrected without shipping a new add-in. Click to check for a newer set."
                    : "The reference files have not been downloaded yet. They are fetched rather than " +
                      "installed, which keeps the add-in small. Click to get them.",
                provisioned ? AssetStates.Ready : AssetStates.Unprovisioned);
        }

        /// <summary>A check is in flight — the only state that disables the button.</summary>
        public static AssetButtonState Checking() => new AssetButtonState(
            new RibbonButtonView("Checking Assets...", "Checking for newer asset files", enabled: false),
            "Comparing the published manifest against what is installed.",
            AssetStates.Checking);

        /// <summary>
        /// No connection. Not a failure — but what it can honestly say depends on whether anything was
        /// ever downloaded. It used to claim "the installed files are still in use" unconditionally,
        /// which on an unprovisioned machine describes files that do not exist: the user is told the
        /// feature is working when they have never received it.
        /// </summary>
        public static AssetButtonState Offline(string localVersion = null) => new AssetButtonState(
            new RibbonButtonView("Assets Offline", "No connection", enabled: true),
            string.IsNullOrEmpty(localVersion)
                ? "No connection, and the reference files have not been downloaded yet. " +
                  "Click to retry once you are back online."
                : $"No connection — the installed files (version {localVersion}) are still in use. " +
                  "Click to retry once you are back online.",
            AssetStates.Offline);

        /// <summary>The check itself could not complete.</summary>
        public static AssetButtonState CheckFailed(string reason, string localVersion = null)
        {
            // "Untouched" is only reassuring if there is something to leave untouched.
            string tail = string.IsNullOrEmpty(localVersion)
                ? " Nothing has been downloaded yet."
                : " The installed files are untouched.";

            return new AssetButtonState(
                new RibbonButtonView("Assets Check Failed", "The check could not be completed", enabled: true),
                (string.IsNullOrWhiteSpace(reason) ? "The check could not be completed." : reason) + tail,
                AssetStates.Failed);
        }

        /// <summary>Some files could not be downloaded; the previous copies survive.</summary>
        public static AssetButtonState Failed(int failed) => new AssetButtonState(
            new RibbonButtonView($"{Count(failed, "Asset")} Failed", "Some files could not be downloaded", enabled: true),
            $"{Count(failed, "file")} could not be downloaded. The previous copies are untouched — " +
            "try again when the connection is steady.",
            AssetStates.Failed);

        /// <summary>Files were refreshed.</summary>
        public static AssetButtonState Updated(int downloaded, string version) => new AssetButtonState(
            new RibbonButtonView($"{Count(downloaded, "Asset")} Updated", "Asset files were refreshed", enabled: true),
            $"{Count(downloaded, "file")} refreshed to version {version}.",
            AssetStates.Updated);

        /// <summary>Checked, nothing to fetch.</summary>
        public static AssetButtonState UpToDate(string version) => new AssetButtonState(
            new RibbonButtonView("Assets Up to Date", "Already on the published version", enabled: true),
            $"Nothing to fetch — already on version {version}.",
            AssetStates.UpToDate);
    }
}
