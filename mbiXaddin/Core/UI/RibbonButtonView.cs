// RibbonButtonView.cs — PURE, dependency-free presentation logic for the License & Data ribbon
// buttons. It references NO VSTO/WinForms/COM/Infrastructure types (only System), so it can be
// file-linked into the net8 test projects exactly like IconButtonPolicy (IconDomain.cs). Decision
// 3-A/9-A: the "which label/screenTip/enabled for which state" logic lives here (testable); the
// command layer only adapts the AddinSnapshot into these primitives and pushes the result to COM.

using System;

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
    /// (Free / Basic / Premium / ...) as the label, so those tier names are ALSO StateIcons keys.
    /// </summary>
    public static class LicenseLabels
    {
        public const string Initializing = "License";
        public const string Offline = "Offline";
        public const string Expired = "Expired";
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
        /// <param name="cachedGrace">Active via the signed OFFLINE entitlement proof (grace window).</param>
        /// <param name="expired">The current profile's status is Expired.</param>
        /// <param name="tierName">Tier name (used as the label AND a StateIcons key) when active.</param>
        /// <param name="registeredName">Registered account name (screen tip only).</param>
        /// <param name="enabled">Precomputed enable gate (AddinSnapshot.CanUseLicense).</param>
        public static RibbonButtonView From(
            bool blocked,
            bool pending,
            bool online,
            bool licenseActive,
            bool cachedGrace,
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
            else if (!online)
            {
                label = LicenseLabels.Offline;
                screenTip = "Network Connection Required";
            }
            else if (licenseActive)
            {
                // Tier is the label; it must match a StateIcons key in icons_map.json.
                label = string.IsNullOrEmpty(tierName) ? LicenseLabels.Subscribe : tierName;
                screenTip = cachedGrace
                    ? "Licensed (offline): " + registeredName
                    : "Licensed: " + registeredName;
            }
            else if (expired)
            {
                label = LicenseLabels.Expired;
                screenTip = "Subscription Ended";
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

        public DataReportSummary(
            bool hasReport, bool isAborted, int passed, int failed,
            int teasers, int sourcesSynced, int sourcesUnchanged)
        {
            HasReport = hasReport;
            IsAborted = isAborted;
            Passed = passed;
            Failed = failed;
            Teasers = teasers;
            SourcesSynced = sourcesSynced;
            SourcesUnchanged = sourcesUnchanged;
        }

        /// <summary>No report available (no sync completed yet this session).</summary>
        public static DataReportSummary None
            => new DataReportSummary(false, false, 0, 0, 0, 0, 0);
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
            if (r.Teasers > 0 && r.SourcesSynced == 0) return "Limited Access";
            if (r.SourcesSynced > 0) return "Up to Date";
            if (r.SourcesUnchanged > 0 && r.SourcesSynced == 0) return "No Changes";
            return "Synchronized";
        }
    }
}
