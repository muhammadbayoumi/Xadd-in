/* ========================================================================================================
 * FILE: NotificationUi.cs
 * NAMESPACE: mbiXaddin.UI.Notifications
 * --------------------------------------------------------------------------------------------------------
 * The UI half of the notification feature. Two classes that only exist for each other, so they live
 * together:
 *
 *   NotificationPresenter  owns the ribbon control — what it says, when it is enabled, what rows it
 *                          lists, and what happens when one is clicked. Nothing else writes to it.
 *   StaleDataNotifier      the first producer: turns a finished sync into notices when it replaced rows
 *                          in a table the user had already pulled from.
 *
 * Neither is reusable outside this feature; splitting them only spread one idea across two files. The
 * shared contract they both speak — Notice, INotificationCenter — is in Core/Notifications, because
 * anything in the add-in may post to it.
 *
 * SINGLE WRITER. The presenter is the only thing that renders notices. Two components deciding what the
 * user sees is how a control ends up disagreeing with the data behind it.
 *
 * THREADING. Notices are posted from background syncs and engines, and the centre deliberately knows
 * nothing about threading or COM — so the presenter marshals to the UI thread itself before touching
 * Office.
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Notifications;
using mbiXaddin.Core.UI;                  // RibbonText.Clamp — the ribbon 1024-char text limit
using mbiXaddin.Infrastructure.Icon;      // IIconService
using mbiXaddin.Infrastructure.Interop;   // InteropConstants.IsExcelBusy
using mbiXaddin.Infrastructure.UI;        // DialogHelper
using mbiXaddin.UI.Commands;              // IActionRouter
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace mbiXaddin.UI.Notifications
{
    // ════════════════════════════════════════════════════════════════════════════════════════════════
    // PRESENTER — the ribbon control
    // ════════════════════════════════════════════════════════════════════════════════════════════════

    internal sealed class NotificationPresenter
    {
        private const string SourceName = "Notify";

        // The control this presenter owns, as named in icons_map.json.
        private const string ControlName = "mnuNotifications";

        // State keys live in Core/UI beside AssetStates, the other explicit-state control, so the test
        // that checks icons_map.json covers every state has ONE place to look. See NotificationStates
        // for why these exist at all.
        private const string StateIdle = NotificationStates.Idle;
        private const string StatePending = NotificationStates.Pending;
        private const string StateError = NotificationStates.Error;

        private readonly RibbonMenu _menu;
        private readonly INotificationCenter _centre;
        private readonly RibbonFactory _factory;
        private readonly SynchronizationContext _ui;
        private readonly IIconService _icons;
        private readonly ILoggerService _log;
        private readonly IAddinState _state;
        private readonly RequiredUpdateLock _ribbonLock;

        private bool _attached;
        private string _appliedState;   // last state applied, so an unchanged render costs no COM write

        /// <param name="ui">
        /// The UI SynchronizationContext, captured by the ribbon during load. Used to marshal renders
        /// triggered by background posts; null means "assume we are already on the UI thread".
        /// </param>
        /// <param name="state">
        /// Subscribed to so this menu re-renders when the ribbon-wide lock releases. Without it the
        /// presenter only ever woke on a notification-centre change, so a lock that released while the
        /// pending list was unchanged left this menu disabled with nothing to reopen it.
        /// </param>
        /// <param name="ribbonLock">
        /// The ribbon's required-update latch — the SAME instance the sweep uses, so the two can never
        /// disagree about whether the ribbon is locked. This used to read
        /// <c>IsBlockedByRequiredUpdate</c> instead, which drops on Checking / Installing / Error /
        /// Idle while the required update is still in force: clicking Install re-enabled this menu for
        /// the length of the network round trip, and a failed install re-enabled it for the session.
        /// Optional — null means the menu never defers to a lock.
        /// </param>
        public NotificationPresenter(
            RibbonMenu menu,
            INotificationCenter centre,
            RibbonFactory factory,
            SynchronizationContext ui,
            IIconService icons = null,
            ILoggerService log = null,
            IAddinState state = null,
            RequiredUpdateLock ribbonLock = null)
        {
            _menu = menu ?? throw new ArgumentNullException(nameof(menu));
            _centre = centre ?? throw new ArgumentNullException(nameof(centre));
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _ui = ui;
            _icons = icons;
            _log = log;
            _state = state;
            _ribbonLock = ribbonLock;
        }

        /// <summary>
        /// Starts rendering. Called once the ribbon is ready to be touched — before that, a render would
        /// race the ribbon's own initialization. Renders immediately so notices posted during startup,
        /// before anyone was listening, still appear.
        /// </summary>
        public void Attach()
        {
            if (_attached) return;
            _attached = true;

            _centre.Changed += Render;
            _menu.ItemsLoading += OnItemsLoading;

            // Every other ribbon owner listens to the state; this one did not, so it woke ONLY when the
            // pending list changed. The ribbon-wide lock engages and releases on update-lane
            // transitions, which change nothing in the notification centre — so a menu disabled by the
            // sweep stayed disabled until an unrelated notice happened to arrive.
            if (_state != null) _state.Changed += OnAddinStateChanged;

            Render();
        }

        public void Detach()
        {
            if (!_attached) return;
            _attached = false;

            _centre.Changed -= Render;
            _menu.ItemsLoading -= OnItemsLoading;
            if (_state != null) _state.Changed -= OnAddinStateChanged;
        }

        private void OnAddinStateChanged(AddinSnapshot snap) => Render();

        // ── The control ─────────────────────────────────────────────────────────────────────────────

        private void Render()
        {
            if (!_attached) return;

            if (_ui != null && SynchronizationContext.Current != _ui)
            {
                _ui.Post(_ => Render(), null);
                return;
            }

            try
            {
                var pending = _centre.Pending;

                // Always visible: a control that vanishes has to be explained, and the user cannot tell
                // "no notifications" from "the feature is broken". Greyed out instead.
                //
                // Enabled is written HERE, never from inside OnItemsLoading. Disabling a dynamic menu
                // from within its own callback is a one-way latch: Office stops asking a disabled
                // control for content, so it can never re-enable itself.
                if (pending.Count == 0)
                {
                    _menu.Enabled = false;
                    _menu.ScreenTip = "No notifications";
                    _menu.SuperTip = "Nothing to report. This lights up when the add-in has something " +
                                     "to tell you that is not worth interrupting you for.";
                    ApplyIconState(StateIdle);
                    return;
                }

                bool anyError = pending.Any(n => n.Level == NoticeLevel.Error);
                ApplyIconState(anyError ? StateError : StatePending);

                // The label is left exactly as the designer set it. A count in it would re-flow the
                // group every time one arrives or is read, dragging neighbouring controls sideways
                // under the user's pointer; the count goes in the list instead, and the ICON carries
                // the state.
                //
                // ...but never re-enable through a required-update lock. This menu is in group2, so the
                // ribbon's sweep also writes it. The two really do interleave: the sweep runs in
                // ApplyStateToControls, which then calls StaleDataNotifier, which posts a notice, which
                // re-enters Render on the very same stack. Only the enable is gated; the disable above
                // is always correct.
                //
                // Read from the LATCH, not from IsBlockedByRequiredUpdate. That flag is
                // `UpdateAvailable && IsUpdateRequired`, so it drops the moment the update lane leaves
                // UpdateAvailable — Checking, Installing, Error, Idle — none of which means the required
                // update went away. Reading it here re-enabled this menu the instant the user clicked
                // Install, and left it live for the rest of the session if the install failed. The latch
                // is the same instance the sweep uses, so the two cannot disagree.
                _menu.Enabled = _ribbonLock?.IsLocked != true;
                _menu.ScreenTip = anyError
                    ? "Something needs your attention"
                    : pending[pending.Count - 1].Title;
                _menu.SuperTip = RibbonText.Clamp(
                    pending.Count == 1
                        ? "One notification. Open it to read the details."
                        : $"{pending.Count} notifications. Open the list and click one to read it.");
            }
            catch (COMException comEx) when (InteropConstants.IsExcelBusy(comEx))
            {
                _log?.LogWarning("Notification render deferred — Excel busy.", SourceName);
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"Notification render failed: {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Switches the control to the icon its manifest entry gives for this state. Skipped when the
        /// state has not changed — a render runs on every Post and every Dismiss, and each apply is a
        /// COM round trip plus a ribbon invalidation.
        ///
        /// Resolution belongs to IconService: this passes a state NAME, and icons_map.json decides the
        /// file. An unknown state or a missing entry falls back to the control's default icon there.
        /// </summary>
        private void ApplyIconState(string state)
        {
            if (_icons == null || state == _appliedState) return;

            _icons.RefreshIconForControl(_menu, ControlName, state);
            _appliedState = state;
        }

        // ── The list ────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Builds one row per pending notice, newest first. Each row carries its Notice in Tag, so a
        /// click dismisses exactly the one that was read — no index or id to keep in step with a list a
        /// background post can change between opening the menu and clicking a row.
        /// </summary>
        private void OnItemsLoading(object sender, RibbonControlEventArgs e)
        {
            var menu = sender as RibbonMenu;
            if (menu == null) return;

            menu.Items.Clear();

            try
            {
                var pending = _centre.Pending;

                // The count lives here rather than in the ribbon label, so opening the list answers
                // "how many?" without the label changing width every time one arrives or is read.
                var header = _factory.CreateRibbonButton();
                header.Label = pending.Count == 1 ? "1 notification" : $"{pending.Count} notifications";
                header.Enabled = false;
                menu.Items.Add(header);
                menu.Items.Add(_factory.CreateRibbonSeparator());

                foreach (var notice in pending.Reverse())
                {
                    var row = _factory.CreateRibbonButton();
                    row.Label = RowLabel(notice);
                    row.ScreenTip = notice.Title;
                    row.SuperTip = RibbonText.Clamp(
                        string.IsNullOrWhiteSpace(notice.Detail)
                            ? "Click to read and dismiss."
                            : notice.Detail + "\n\nClick to read and dismiss.");
                    row.Tag = notice;
                    row.Click += OnRowClick;
                    menu.Items.Add(row);
                }

                if (pending.Count > 1)
                {
                    menu.Items.Add(_factory.CreateRibbonSeparator());
                    var all = _factory.CreateRibbonButton();
                    all.Label = $"Dismiss all ({pending.Count})";
                    all.ScreenTip = "Clear every notification without opening them";
                    all.Click += (s, a) => _centre.Clear();
                    menu.Items.Add(all);
                }
            }
            catch (Exception ex)
            {
                // Thrown inside Office's getContent callback — swallow rather than let it cross the COM
                // boundary, and leave the user a row saying so instead of a silently empty list.
                _log?.LogWarning($"Building the notification list failed: {ex.Message}", SourceName);
                var oops = _factory.CreateRibbonButton();
                oops.Label = "Could not list notifications";
                oops.Enabled = false;
                menu.Items.Add(oops);
            }
        }

        /// <summary>One row: the time, a mark when the level is not routine, and the title.</summary>
        private static string RowLabel(Notice n)
        {
            string mark = n.Level == NoticeLevel.Error ? "✖ "
                        : n.Level == NoticeLevel.Warning ? "▲ "
                        : "";
            return $"{mark}[{n.At:HH:mm}] {n.Title}";
        }

        /// <summary>
        /// Opens one notice in full, then dismisses it. Dismissing only after the dialog closes means a
        /// notice that leaves the list is always one the user has actually seen.
        /// </summary>
        private void OnRowClick(object sender, RibbonControlEventArgs e)
        {
            var notice = (sender as RibbonButton)?.Tag as Notice;
            if (notice == null) return;

            string body = string.IsNullOrWhiteSpace(notice.Detail)
                ? notice.Title
                : notice.Title + "\n\n" + notice.Detail;
            body += $"\n\n({notice.At:yyyy-MM-dd HH:mm})";

            switch (notice.Level)
            {
                case NoticeLevel.Error: DialogHelper.ShowError(body, "Notification"); break;
                case NoticeLevel.Warning: DialogHelper.ShowWarning(body, "Notification"); break;
                default: DialogHelper.ShowInfo(body, "Notification"); break;
            }

            // Raises Changed → Render; the control greys out once this was the last one.
            _centre.Dismiss(notice);
        }
    }

    // ════════════════════════════════════════════════════════════════════════════════════════════════
    // PRODUCER — finished sync → notices
    // ════════════════════════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Turns "the sync replaced rows in a table you had already pulled from" into notices.
    ///
    /// Actions run as soon as the local registry is primed rather than waiting for the whole boot
    /// pipeline (see ActionRouter) — ~3.5 s instead of the 14-36 s that was measured. That is safe,
    /// because those actions read data already on disk, but it means a user can export a table seconds
    /// before the sync replaces its rows. This is how they find out.
    ///
    /// ActionRouter decides WHAT went stale — it is the only thing that knows what the user touched.
    /// This decides only when to ask, and how to phrase the answer.
    /// </summary>
    internal sealed class StaleDataNotifier
    {
        private readonly IActionRouter _router;
        private readonly INotificationCenter _centre;

        /// <summary>
        /// FinishedAt of the last sync run already measured. Identifies the RUN, so repeated snapshots
        /// of the same run are ignored while a genuinely new run is not.
        /// </summary>
        private DateTime? _lastReportedSyncAt;

        public StaleDataNotifier(IActionRouter router, INotificationCenter centre)
        {
            _router = router ?? throw new ArgumentNullException(nameof(router));
            _centre = centre ?? throw new ArgumentNullException(nameof(centre));
        }

        /// <summary>
        /// Called for every state snapshot. Posts a notice per table that this sync re-ingested AND the
        /// user had already acted on. A sync that changed nothing they touched posts nothing.
        /// </summary>
        public void OnStateChanged(AddinSnapshot snap)
        {
            if (snap?.DataSync == null) return;
            if (snap.DataSync.Status != DataSyncStatus.Succeeded) return;

            // Act on the TRANSITION into Succeeded, not on the state. The caller runs for every snapshot
            // — icon status, licence, update lane — and the sync status stays Succeeded between syncs,
            // so without this each unrelated change would call TakeStaleEntities again. That drains the
            // router's record of what the user has touched SINCE the sync (so the next real change goes
            // unreported) and re-measures those actions against the previous run's report (so a stale
            // notice can fire for a sync that predates them).
            //
            // FinishedAt is only non-null because STEP 5 now stamps the report before snapshotting it;
            // it used to be set in a finally that ran afterwards, which made this guard reject every run.
            var report = snap.DataSync.LastReport;
            if (report?.FinishedAt == null) return;
            if (_lastReportedSyncAt == report.FinishedAt) return;
            _lastReportedSyncAt = report.FinishedAt;

            // Nothing to say about a sync the user started themselves. The value of this notice is
            // proportional to surprise: a background run changing data under them is a surprise;
            // clicking "Update Data" and getting updated data is not.
            //
            // Checked BEFORE consuming the router's record, which is the opposite of what this did at
            // first. That earlier order was safe only while a full sync was the only thing producing a
            // report. Once "Update Table" started producing one too, every single-table click drained
            // the record of everything the user had touched and then returned without reporting any of
            // it: export Sika, click Update Table on Bitumen, and a later background sync that really
            // does change Sika has nothing left to compare against.
            if (report.IsUserAction) return;

            // Clears the record even when it returns nothing, so this run cannot be re-reported.
            var stale = _router.TakeStaleEntities(report);
            if (stale == null || stale.Count == 0) return;


            // ONE notice per table, not one combined line. Two tables changing is two things the user has
            // to act on separately — re-exporting Sika says nothing about Bitumen — and a single row
            // reading "2 tables" hides which, so it has to be opened just to find out. The key is per
            // entity, so a table that keeps being re-synced still occupies one row.
            foreach (string entity in stale)
            {
                _centre.Info(
                    $"{entity} has new data",
                    $"The sync replaced the rows in {entity}. Anything you exported or opened from it " +
                    "beforehand came from the previous copy — re-run that to pick up the new data.",
                    key: "data-refreshed:" + entity);
            }
        }
    }
}
