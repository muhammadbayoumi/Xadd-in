// RibbonButtonView.cs — PURE, dependency-free presentation logic for the License & Data ribbon
// buttons. It references NO VSTO/WinForms/COM/Infrastructure types (only System), so it can be
// file-linked into the net8 test projects exactly like IconButtonPolicy (IconDomain.cs). Decision
// 3-A/9-A: the "which label/screenTip/enabled for which state" logic lives here (testable); the
// command layer only adapts the AddinSnapshot into these primitives and pushes the result to COM.

using System;
using mbiXaddin.Core;   // IconSyncStatus (pure, linkable — lives in Infrastructure/Icon/IconDomain.cs)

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
        public const string Initializing = "License";
        public const string Offline = "Offline";
        public const string Expired = "Expired";
        public const string Suspended = "Suspended";
        public const string Subscribe = "Subscribe";
    }

    /// <summary>
    /// Data-button labels. Same StateIcons contract as <see cref="LicenseLabels"/>: each value is a
    /// StateIcons key in icons_map.json.
    /// </summary>
    public static class DataLabels
    {
        public const string Initializing = "Data";
        public const string Online = "Online";
        public const string Offline = "Offline";
        public const string Idle = "Idle";
        public const string Frozen = "Frozen";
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
                label = LicenseLabels.Initializing;
                screenTip = "Update Required";
            }
            else if (pending)
            {
                // Check running, or connectivity/first result not yet known.
                label = LicenseLabels.Initializing;
                screenTip = "Updating Status";
            }
            else if (licenseActive)
            {
                // Active entitlement: show the tier (label = StateIcons key), but the screen tip is
                // HONEST about HOW we know it — verified live, grace proof, or stale last-known after a
                // failed re-check. Checked BEFORE the offline branch so grace/last-known still show the
                // tier when offline.
                label = string.IsNullOrEmpty(tierName) ? LicenseLabels.Subscribe : tierName;
                if (verified)
                    screenTip = "Licensed: " + registeredName;
                else if (grace)
                    screenTip = "Licensed (offline, pending verification): " + registeredName;
                else
                    screenTip = "Licensed (last known — re-check failed): " + registeredName;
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
                // NOT "not registered". Reuse the neutral License label (no new StateIcons key).
                label = LicenseLabels.Initializing;
                screenTip = "Verification failed — click to retry";
            }
            else if (!online)
            {
                label = LicenseLabels.Offline;
                screenTip = "Network Connection Required";
            }
            else
            {
                label = LicenseLabels.Subscribe;
                screenTip = "Activation Required";
            }

            return new RibbonButtonView(label, screenTip, enabled);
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

        public DataReportSummary(
            bool hasReport, bool isAborted, int passed, int failed,
            int teasers, int sourcesSynced, int sourcesUnchanged, int sourcesBlocked)
        {
            HasReport = hasReport;
            IsAborted = isAborted;
            Passed = passed;
            Failed = failed;
            Teasers = teasers;
            SourcesSynced = sourcesSynced;
            SourcesUnchanged = sourcesUnchanged;
            SourcesBlocked = sourcesBlocked;
        }

        /// <summary>No report available (no sync completed yet this session).</summary>
        public static DataReportSummary None
            => new DataReportSummary(false, false, 0, 0, 0, 0, 0, 0);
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
            // Disabled states first (order matters — blocked/boot/running win over connectivity).
            if (blocked)
                return new RibbonButtonView(DataLabels.Initializing, "Update Required", false);
            if (!dataReady)
                return new RibbonButtonView(DataLabels.Initializing, "System Initializing", false);
            if (running)
                return new RibbonButtonView(DataLabels.Initializing, "Synchronization in Progress", false);

            // Offline: Idle (no data) / Offline (synced this session) / Frozen (stale cache).
            if (!online)
            {
                if (!hasLocalData)
                    return new RibbonButtonView(DataLabels.Idle, "No Connection & No Data", true);
                if (report.HasReport)
                    return new RibbonButtonView(DataLabels.Offline, "Connection Lost", true);
                return new RibbonButtonView(DataLabels.Frozen, "Using Cached Data", true);
            }

            // Online sub-states.
            if (failed)
                return new RibbonButtonView(DataLabels.Online, "Sync Failed", true);
            if (report.HasReport)
                return new RibbonButtonView(DataLabels.Online, ReportScreenTip(report), true);
            if (hasLocalData)
                return new RibbonButtonView(DataLabels.Online, "Ready", true);
            return new RibbonButtonView(DataLabels.Online, "Awaiting Sync", true);
        }

        /// <summary>Screen tip for a completed sync, summarizing its outcome.</summary>
        public static string ReportScreenTip(DataReportSummary r)
        {
            if (r.IsAborted) return "Sync Aborted";
            if (r.Failed > 0 && r.Passed > 0) return "Partial (" + r.Failed + " failed)";
            if (r.Failed > 0 && r.Passed == 0) return "Sync Failed";
            // Limited Access = the user got NO fresh data because every eligible source was blocked —
            // whether a teaser (upgrade needed) OR a hard license/region block (D-2). Previously only
            // teasers were caught, so a fully-blocked run misreported as "Synchronized".
            if ((r.Teasers > 0 || r.SourcesBlocked > 0) && r.SourcesSynced == 0) return "Limited Access";
            if (r.SourcesSynced > 0) return "Up to Date";
            if (r.SourcesUnchanged > 0 && r.SourcesSynced == 0) return "No Changes";
            return "Synchronized";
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
        public const string Synchronizing = "Version";
        public const string Installing = "Updating...";
        public const string RestartExcel = "Restart Excel";
        public const string CheckForUpdates = "Check for Updates";
        public const string Error = "Update Error";
        public const string Critical = "Critical Update";
        public const string Available = "Update Available";
        public const string UpToDate = "Up to Date";
    }

    /// <summary>
    /// Coarse presentation phase for the Update button, computed by UpdateCommand from the snapshot.
    /// Kept separate from UpdateStatus (which lives in the non-linkable AddinState.cs) so this view is
    /// net8-linkable. NOTE: NotChecked (Idle, online, ready) is DISTINCT from UpToDate (a real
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
        NotChecked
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
                    label = UpdateLabels.Synchronizing; screenTip = "Synchronizing with server"; break;
                case UpdateButtonPhase.Installing:
                    label = UpdateLabels.Installing; screenTip = "Downloading update package"; break;
                case UpdateButtonPhase.RestartRequired:
                    label = UpdateLabels.RestartExcel; screenTip = "Update Ready for Activation"; break;
                case UpdateButtonPhase.Offline:
                    label = UpdateLabels.CheckForUpdates; screenTip = "Network Connection Required"; break;
                case UpdateButtonPhase.Error:
                    label = UpdateLabels.Error; screenTip = "Sync Cycle Interrupted"; break;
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
    }

    /// <summary>
    /// Maps the icon-sync facts to a RibbonButtonView. Reuses the existing IconSyncStatus enum and (for
    /// Enabled) IconButtonPolicy. Cached is honest: cached icons are shown but were not server-verified
    /// this attempt (offline / repository unreachable / first boot). SuperTip stays command-side.
    /// </summary>
    public static class IconButtonView
    {
        public static RibbonButtonView From(
            IconSyncStatus state,
            bool blocked,
            bool isOnline,
            bool enabled,
            int percent,
            string displayVersion)
        {
            string label;
            string screenTip;

            if (blocked)
            {
                // A required add-in update blocks the whole ribbon (parity with License/Data).
                label = IconLabels.Locked; screenTip = "Update Required";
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
                label = IconLabels.Offline; screenTip = "Network Connection Required";
            }
            else if (state == IconSyncStatus.Cached)
            {
                // Online but the repository was not verified this attempt.
                label = IconLabels.Cached; screenTip = "Using cached icons — repository not verified";
            }
            else if (state == IconSyncStatus.Error)
            {
                label = IconLabels.Error; screenTip = "Last Sync Interrupted";
            }
            else if (state == IconSyncStatus.Succeeded)
            {
                label = IconLabels.Succeeded; screenTip = "New Icons Applied — v." + displayVersion;
            }
            else if (state == IconSyncStatus.UpToDate)
            {
                label = IconLabels.UpToDate; screenTip = "Icons Synchronized — v." + displayVersion;
            }
            else // Idle
            {
                label = IconLabels.Idle; screenTip = "Icons Not Verified Yet";
            }

            return new RibbonButtonView(label, screenTip, enabled);
        }
    }
}
