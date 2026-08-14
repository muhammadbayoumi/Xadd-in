/* ========================================================================================================
 * FILE: ClickThrottle.cs  (Core.UI)
 * --------------------------------------------------------------------------------------------------------
 * The consecutive-click window every ribbon command button enforces, in one place a test can reach.
 *
 * It existed FIVE times — once per command — as the same nine lines with one noun changed. The line count
 * is not the point: each copy sat inside a class holding a VSTO RibbonButton, so no test could reach any
 * of them, and the five drifted. That is what this file is for.
 *
 * ── WHY ShouldThrottle AND Stamp ARE TWO CALLS ─────────────────────────────────────────────────────────
 * They look like one operation and are not, and folding them together would silently change behaviour on
 * four of the five buttons.
 *
 * IconCommand stamps only AFTER its busy-check has passed, and says why at the line that does it:
 * "stamp only when a sync attempt actually PROCEEDS — stamping before the busy-skip used to debounce-lock
 * the next click even though nothing had run." The other four stamp immediately after the check, so a
 * click that is then turned away — offline, or a lane already busy — still starts the clock, and the
 * user's next click is refused for a run that never happened.
 *
 * Keeping the calls separate preserves each caller's placement exactly, and moves the difference to a
 * visible line at the call site instead of leaving it buried in one copy of five. Whether the other four
 * should adopt IconCommand's placement is a behaviour question, and deliberately not settled here.
 * ======================================================================================================== */

using System;

namespace mbiXaddin.Core.UI
{
    /// <summary>
    /// Refuses a click that arrives too soon after the previous run. One instance per button, and not
    /// thread-safe by design — each caller's entry gate already serialises access to it.
    /// </summary>
    public sealed class ClickThrottle
    {
        /// <summary>
        /// The window all five buttons share, so they throttle alike. Each command used to declare its
        /// own copy of this number — four of them as <c>double</c>, one as <c>int</c>.
        /// </summary>
        public const double DefaultWindowSeconds = 3.0;

        private readonly double _windowSeconds;
        private DateTime _lastRun;

        public ClickThrottle(double windowSeconds = DefaultWindowSeconds)
        {
            _windowSeconds = windowSeconds;
            _lastRun = DateTime.MinValue;   // never stamped → the first click is always admitted
        }

        /// <summary>The window, in seconds.</summary>
        public double WindowSeconds => _windowSeconds;

        /// <summary>
        /// True when <paramref name="now"/> still falls inside the window opened by the last
        /// <see cref="Stamp"/>. <paramref name="waitSeconds"/> is what to tell the user: rounded UP, and
        /// never below 1, so the message can never read "try again in 0 seconds".
        /// </summary>
        public bool ShouldThrottle(DateTime now, out int waitSeconds)
        {
            double since = (now - _lastRun).TotalSeconds;

            // A NEGATIVE gap means the clock moved BACKWARDS — a DST shift, an NTP correction, someone
            // editing the system time. All five copies read `since < window`, so they treated that as
            // "far too soon", derived a wait from a negative number, and could lock the button for hours.
            // This guard is the one deliberate behaviour change in the extraction: a clock that jumps
            // back now admits the click instead of trapping the user behind it.
            if (since < 0 || since >= _windowSeconds)
            {
                waitSeconds = 0;
                return false;
            }

            waitSeconds = (int)Math.Ceiling(_windowSeconds - since);
            if (waitSeconds < 1) waitSeconds = 1;
            return true;
        }

        /// <summary>
        /// Opens the window. Call it where the run actually PROCEEDS — see the note at the top of this
        /// file for why that placement belongs to the caller and not to this type.
        /// </summary>
        public void Stamp(DateTime now) => _lastRun = now;

        /// <summary>Closes the window so the next click is admitted. For a deliberate reset.</summary>
        public void Reset() => _lastRun = DateTime.MinValue;
    }
}
