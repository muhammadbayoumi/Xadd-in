using mbiXaddin.Core;

namespace mbiXaddin.Infrastructure.Icon
{
    // ════════════════════════════════════════════════════════════════════════════
    // Decision 11-A + 7-A — pure, testable button-state logic for the "Sync Icons" ribbon button.
    //
    // Extracted from IconCommand so the enabled/terminal-state rules can be unit-tested under net8
    // (IconCommand itself depends on WinForms/VSTO and is not linkable). Operates on PRIMITIVES
    // unpacked from AddinSnapshot rather than the snapshot type, keeping it dependency-free.
    //
    // 7-A: ComputeEnabled now honours the required-update block, so IconCommand can be the SINGLE
    // owner of btnSyncIcons.Enabled — the previous split ownership (mbiXRibbon also wrote it, but
    // ignored `blocked` there vs here) is removed.
    // ════════════════════════════════════════════════════════════════════════════
    public static class IconButtonPolicy
    {
        /// <summary>
        /// Whether the "Sync Icons" button should be enabled.
        /// </summary>
        /// <param name="isOnline">Snapshot connectivity is Online.</param>
        /// <param name="isBusy">Snapshot IsBusy (booting / connectivity check / network recovery).</param>
        /// <param name="isIconBusy">Snapshot IsIconBusy (already covers Checking/Syncing).</param>
        /// <param name="isBlockedByRequiredUpdate">A mandatory update is blocking the whole UI.</param>
        public static bool ComputeEnabled(bool isOnline, bool isBusy, bool isIconBusy, bool isBlockedByRequiredUpdate)
        {
            // A required update blocks the entire ribbon — the sync button included.
            if (isBlockedByRequiredUpdate)
                return false;

            // Offline is the one state where we keep the button active so the user can retry
            // connectivity — but only when nothing else is busy.
            if (!isOnline && !isBusy)
                return true;

            return !isBusy && !isIconBusy;
        }

        /// <summary>
        /// A terminal state is one the sync machine can rest in — sync is no longer in-flight.
        /// </summary>
        public static bool IsTerminalState(IconSyncStatus state)
        {
            return state == IconSyncStatus.Succeeded
                || state == IconSyncStatus.UpToDate
                || state == IconSyncStatus.Error
                || state == IconSyncStatus.Idle;
        }
    }
}
