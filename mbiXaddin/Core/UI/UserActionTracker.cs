/* ========================================================================================================
 * FILE: UserActionTracker.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * Decides WHOSE work the user is currently driving. Pure, so the decision is testable — the state service
 * that publishes it lives in AddinState.cs, which no net8 test project linked when this was written
 * (UI.Tests links it since M1 part (b1)).
 *
 * WHAT IT REPLACES, AND WHY THAT MATTERED.
 * The origin used to be one boolean-shaped flag: BeginUserAction set it to UserAction and the returned
 * scope set it straight back to Background on dispose. Services read it before showing a dialog, asking in
 * effect "is SOMEONE doing SOMETHING?". Two failures followed, and both reached the user as an
 * interruption they could not explain:
 *
 *   NOT COUNTED. UpdateCommand opens a scope for the check and a second, nested one for the install.
 *   Closing the inner scope flipped the flag to Background while the outer was still open, so every
 *   status-bar line written afterwards was silently discarded.
 *
 *   NOT ATTRIBUTED. Boot and reconnect run four services at once. One click on any button answered "yes"
 *   for all of them, so a background icon-sync or licence failure popped a modal about a lane the user had
 *   never touched. It also made a Data click — which re-verifies the licence inside its own scope — able
 *   to raise a red "License Security" box on the Data button.
 *
 * So the question a service must ask is not "is a user action in flight" but "is the user driving MY
 * lane", and the answer has to survive nesting. That is all this class does.
 * ======================================================================================================== */

using System.Collections.Generic;

namespace mbiXaddin.Core.UI
{
    /// <summary>
    /// Ref-counted, lane-attributed record of the user-driven operations currently in flight.
    /// Not thread-safe by itself — the caller holds the lock, as the state service already does.
    /// </summary>
    public sealed class UserActionTracker
    {
        // Lane -> how many scopes are open for it. A lane is present only while its count is above zero,
        // so Lanes is always exactly the set that is live.
        private readonly Dictionary<BootLane, int> _lanes = new Dictionary<BootLane, int>();

        /// <summary>Scopes open in total, including the lane-less ones (an export, a download).</summary>
        public int Depth { get; private set; }

        /// <summary>True while ANY user-driven operation is in flight — the status bar's question.</summary>
        public bool IsActive => Depth > 0;

        /// <summary>Bit per live lane, for carrying on an immutable snapshot.</summary>
        public int LaneMask
        {
            get
            {
                int mask = 0;
                foreach (var lane in _lanes.Keys) mask |= 1 << (int)lane;
                return mask;
            }
        }

        /// <summary>Is the user driving this lane right now? The question a service must ask before interrupting.</summary>
        public bool IsActiveFor(BootLane lane) => _lanes.ContainsKey(lane);

        /// <summary>Opens a scope that belongs to no single lane.</summary>
        public void Enter() => Depth++;

        /// <summary>Opens a scope on one lane.</summary>
        public void Enter(BootLane lane)
        {
            Depth++;
            _lanes[lane] = (_lanes.TryGetValue(lane, out int n) ? n : 0) + 1;
        }

        /// <summary>Closes a lane-less scope. Never goes below zero — a stray dispose must not unbalance the count.</summary>
        public void Exit()
        {
            if (Depth > 0) Depth--;
        }

        /// <summary>Closes a scope on one lane. The lane stays live until its LAST scope closes.</summary>
        public void Exit(BootLane lane)
        {
            if (Depth > 0) Depth--;

            if (!_lanes.TryGetValue(lane, out int n)) return;
            if (n <= 1) _lanes.Remove(lane);
            else _lanes[lane] = n - 1;
        }

        /// <summary>Reads the mask written onto a snapshot. Static so the snapshot needs no reference to this class.</summary>
        public static bool MaskHas(int laneMask, BootLane lane) => (laneMask & (1 << (int)lane)) != 0;
    }
}
