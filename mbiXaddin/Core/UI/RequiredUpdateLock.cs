/* ========================================================================================================
 * FILE: RequiredUpdateLock.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * Decides WHEN the ribbon-wide lock for a required update is on. Pure, so the decision is testable —
 * the sweep that applies it lives in mbiXRibbon and cannot be.
 *
 * A check, a transfer, an error or losing the connection cannot release the lock.
 * A completed check can withdraw the requirement for a manual or staged update.
 * For UpdateAvailable and RestartRequired the snapshot includes the current policy.
 * Only the user closes Excel.
 * ======================================================================================================== */

namespace mbiXaddin.Core.UI
{
    /// <summary>
    /// Latching gate for the required-update ribbon lock. Feed it every state change; ask it whether
    /// the ribbon should be locked.
    /// </summary>
    public sealed class RequiredUpdateLock
    {
        /// <summary>True while the ribbon must stay locked.</summary>
        public bool IsLocked { get; private set; }

        /// <summary>
        /// Records one state observation and returns the resulting lock state.
        /// </summary>
        /// <param name="blockedNow">
        /// The snapshot's IsBlockedByRequiredUpdate. True latches the lock on.
        /// </param>
        /// <param name="state">
        /// The current update status. An offline check preserves the last mandatory policy.
        /// </param>
        public bool Observe(bool blockedNow, UpdateStatus state)
        {
            if (blockedNow) IsLocked = true;
            else if (state == UpdateStatus.UpToDate || state == UpdateStatus.RequirementWithdrawn ||
                     state == UpdateStatus.BackgroundReady ||
                     state == UpdateStatus.UpdateAvailable || state == UpdateStatus.RestartRequired)
                IsLocked = false;

            return IsLocked;
        }

        /// <summary>Clears the latch. For a deliberate reset — not part of the normal state flow.</summary>
        public void Reset() => IsLocked = false;
    }
}
