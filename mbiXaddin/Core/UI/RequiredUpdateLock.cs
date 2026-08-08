/* ========================================================================================================
 * FILE: RequiredUpdateLock.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * Decides WHEN the ribbon-wide lock for a required update is on. Pure, so the decision is testable —
 * the sweep that applies it lives in mbiXRibbon and cannot be.
 *
 * WHY IT IS A LATCH AND NOT A MIRROR OF THE SNAPSHOT.
 * `IsBlockedByRequiredUpdate` is `UpdateState == UpdateAvailable && IsUpdateRequired`. That flag drops
 * the moment the state machine leaves UpdateAvailable — which it does for Checking, Installing, Error
 * and Idle, none of which means the required update went away:
 *
 *   - Clicking the install button sets Checking BEFORE awaiting the network, so mirroring the flag
 *     unlocked the entire ribbon for the length of that round trip.
 *   - A failed install lands on Error and the lock never came back for the rest of the session.
 *   - A reconnect check against an unreachable server lands on Idle, unlocking the ribbon with no user
 *     action at all, on a build the server declared mandatory.
 *
 * So the lock LATCHES on first sight of the block, and releases on exactly one signal: UpToDate, which
 * this codebase only ever sets after a check genuinely reached the server and found nothing newer
 * (UpdateStatus.Idle is deliberately distinct from UpToDate for that reason). Every other state leaves
 * the latch where it is.
 *
 * The normal way out is unchanged and unaffected: installing restarts Excel, and the next session
 * starts with no latch.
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
        /// The current update status. Only <see cref="UpdateStatus.UpToDate"/> releases the latch: it is
        /// the one status that means a check reached the server and found nothing newer. Idle means the
        /// check did NOT complete, which is why the two are separate statuses in this codebase.
        /// </param>
        public bool Observe(bool blockedNow, UpdateStatus state)
        {
            if (blockedNow) IsLocked = true;
            else if (state == UpdateStatus.UpToDate) IsLocked = false;

            return IsLocked;
        }

        /// <summary>Clears the latch. For a deliberate reset — not part of the normal state flow.</summary>
        public void Reset() => IsLocked = false;
    }
}
