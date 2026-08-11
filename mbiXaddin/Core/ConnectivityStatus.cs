/* ========================================================================================================
 * FILE: ConnectivityStatus.cs
 * NAMESPACE: mbiXaddin.Core
 * --------------------------------------------------------------------------------------------------------
 * Moved out of AddinState.cs for the same reason BootLane was: it references nothing, so on its own it
 * can be file-linked into the net8 test projects, and the view models that branch on it become testable
 * without dragging the whole state service along.
 *
 * WHY THE FOUR VALUES ARE NOT THREE. "Unknown" is not a polite way of saying Offline — it is the state
 * before anyone has looked, and collapsing the two produced a real defect: IsOnline is
 * `Connectivity == Online`, so during the window between ribbon load and the first probe the icon button
 * told a perfectly connected user "Offline Icons". Harmless while the rest of the ribbon was there to
 * contradict it; not harmless once that button became the only thing on screen during a first run.
 * ======================================================================================================== */

namespace mbiXaddin.Core
{
    public enum ConnectivityStatus
    {
        /// <summary>Not determined yet — no probe has completed. NOT the same as Offline.</summary>
        Unknown,

        /// <summary>A probe is in flight.</summary>
        Checking,

        /// <summary>A request has actually succeeded.</summary>
        Online,

        /// <summary>Confirmed unreachable — someone looked, and there was nothing there.</summary>
        Offline
    }
}
