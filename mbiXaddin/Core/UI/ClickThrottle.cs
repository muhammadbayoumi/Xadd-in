/* ========================================================================================================
 * FILE: ClickThrottle.cs  (Core.UI)
 * --------------------------------------------------------------------------------------------------------
 * The consecutive-click window every ribbon command button enforces, in one place a test can reach.
 *
 * It existed FIVE times — once per command — as the same nine lines with one noun changed. The line count
 * is not the point: each copy sat inside a class holding a VSTO RibbonButton, so no test could reach any
 * of them, and the five drifted. That is what this file is for.
 *
 * ── WHY THE CLOCK IS A STOPWATCH AND NOT DateTime.Now ──────────────────────────────────────────────────
 * This measures an ELAPSED INTERVAL, and the wall clock is not an interval source: it is adjusted. A DST
 * shift, an NTP correction or somebody editing the system time moves it, forwards or backwards, under a
 * measurement already in progress.
 *
 * The five copies read `since < window` against DateTime.Now, so a clock that moved BACKWARDS derived the
 * wait from a negative number and could refuse the button for hours. The first extraction answered that
 * with a `since < 0` guard — which fixed the symptom and left the cause, and left the opposite hole wide
 * open: a clock that jumps FORWARDS skips the window entirely and admits the repeat click it exists to
 * refuse.
 *
 * A Stopwatch cannot do either. It counts from a monotonic tick source that no clock adjustment touches,
 * so there is no backwards case to guard and no forwards case to miss. The whole class of defect stops
 * existing rather than being special-cased — and this is the project's own established pattern: every
 * other elapsed-time measurement here already uses Stopwatch (Bootstrapper, DownloadEngine, ExportEngine,
 * HttpClientService, DataIngestionService). This file was the only place measuring a duration any other way.
 *
 * ── WHY ShouldRefuse AND Stamp ARE TWO CALLS ───────────────────────────────────────────────────────────
 * They look like one operation and are not. Asking happens at the top of a click; the window opens only
 * once the run has actually PROCEEDED — past the busy check, past the connectivity abort. No type can
 * know where that point is in a caller's method, so the caller places it.
 *
 * IconCommand always did this, and says why at the line that does it: "stamp only when a sync attempt
 * actually PROCEEDS — stamping before the busy-skip used to debounce-lock the next click even though
 * nothing had run." The other four used to stamp on entry, so a click later turned away — offline, or a
 * lane already busy — still started the clock and refused the user's next, legitimate click for a run
 * that never happened, in a message claiming the button HAD just done the work.
 *
 * All five now stamp where the work begins. Folding the stamp into ShouldRefuse would put it back at the
 * top of the click and undo exactly that.
 *
 * ── WHY THE WORDS LIVE HERE TOO ────────────────────────────────────────────────────────────────────────
 * The window alone was not the whole duplicate. Every caller also wrote the same two lines — log the
 * refusal, then show CommandDialogCopy.Throttled — with one noun changed, and nothing tied a command to
 * its own noun: passing another button's phrase compiled, shipped, and no test could see it.
 *
 * So a throttle is constructed WITH the words it refuses in. The phrase is bound once, beside the button
 * it belongs to, and ShouldRefuse hands back a finished refusal. What stays at the call site is the
 * placement decision, which is the one thing that genuinely differs between the five.
 *
 * ── WHAT THIS DOES NOT COVER ───────────────────────────────────────────────────────────────────────────
 * The window opens where the caller Stamps — at the start of the actual run. For a run SHORTER than the window
 * (the case this exists for: an unchanged server answers in well under a second, and an asset pass in
 * ~400 ms) that covers the gap between runs. For a run LONGER than the window the window has already
 * expired by the time the run ends, so a click straight after a slow sync is admitted: there the entry
 * gate, held for the whole operation, is the thing preventing overlap. Gate stops OVERLAPPING clicks;
 * throttle stops CONSECUTIVE ones; neither is the other.
 * ======================================================================================================== */

using System;
using System.Diagnostics;

namespace mbiXaddin.Core.UI
{
    /// <summary>
    /// A click the throttle turned away, with everything the caller needs to answer it: what to tell the
    /// user and what to write in the log. Returned ready to use so the two lines that say it are written
    /// once rather than once per button.
    /// </summary>
    public struct ClickRefusal
    {
        internal ClickRefusal(int waitSeconds, DialogCopy copy, string logMessage)
        {
            WaitSeconds = waitSeconds;
            Copy = copy;
            LogMessage = logMessage;
        }

        /// <summary>Whole seconds left in the window — rounded UP, and never below 1.</summary>
        public int WaitSeconds { get; private set; }

        /// <summary>The shared throttle copy, already carrying this button's phrase and this wait.</summary>
        public DialogCopy Copy { get; private set; }

        /// <summary>The log line, in the one wording all five buttons now share.</summary>
        public string LogMessage { get; private set; }
    }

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
        private readonly string _pastTensePhrase;
        private readonly string _logLabel;

        // Exactly one of these is set. The Stopwatch is the production clock; the Func is how a test
        // supplies its own seconds without waiting for real ones to pass. Kept as two explicit fields
        // rather than one Func so the shipped path allocates no closure and reads plainly.
        private readonly Stopwatch _clock;
        private readonly Func<double> _testClock;

        // Negative infinity means "never stamped": the first subtraction yields +infinity, which is
        // >= any finite window, so the first click is admitted without needing a separate flag.
        private double _lastRunSeconds = double.NegativeInfinity;

        /// <param name="pastTensePhrase">
        /// What the button just did, past tense, to drop into the shared sentence: "checked for updates",
        /// "synced your data", "checked your reference files". Bound here, beside the button, because
        /// nothing else ties a command to its own wording.
        /// </param>
        /// <param name="logLabel">
        /// How this button names itself in the log: "Sync", "Update check", "Asset check".
        /// </param>
        /// <param name="windowSeconds">The window. Must be positive and finite.</param>
        /// <param name="clockSeconds">
        /// A monotonic seconds source, for tests only. Production leaves it null and gets a Stopwatch.
        /// </param>
        public ClickThrottle(
            string pastTensePhrase,
            string logLabel,
            double windowSeconds = DefaultWindowSeconds,
            Func<double> clockSeconds = null)
        {
            if (string.IsNullOrWhiteSpace(pastTensePhrase))
                throw new ArgumentException(
                    "A throttle needs the phrase it refuses in — without it the dialog reads " +
                    "'mbiX add-in  a few seconds ago.'", nameof(pastTensePhrase));

            if (string.IsNullOrWhiteSpace(logLabel))
                throw new ArgumentException(
                    "A throttle needs a log label, or a refused click cannot be traced to its button.",
                    nameof(logLabel));

            // Rejected rather than clamped, deliberately. A NaN window makes every comparison below false,
            // so the throttle would refuse every click forever and the button would be dead for the
            // session — saying "try again in 1 second" each time. Zero or negative disables it silently.
            // Both are caller bugs, and a constructor that throws names the bug where it was made.
            if (double.IsNaN(windowSeconds) || double.IsInfinity(windowSeconds) || windowSeconds <= 0.0)
                throw new ArgumentOutOfRangeException(
                    nameof(windowSeconds), windowSeconds,
                    "The click window must be a positive, finite number of seconds.");

            _pastTensePhrase = pastTensePhrase;
            _logLabel = logLabel;
            _windowSeconds = windowSeconds;

            if (clockSeconds != null) _testClock = clockSeconds;
            else _clock = Stopwatch.StartNew();
        }

        /// <summary>The window, in seconds.</summary>
        public double WindowSeconds => _windowSeconds;

        /// <summary>Monotonic seconds since this throttle was created. Never decreases.</summary>
        private double Now => _testClock != null ? _testClock() : _clock.Elapsed.TotalSeconds;

        /// <summary>
        /// True when the click arrived inside the window opened by the last <see cref="Stamp"/>, in which
        /// case <paramref name="refusal"/> carries the words to answer it with. There is no backwards-clock
        /// case to handle: the source is monotonic, so <c>since</c> cannot be negative.
        /// </summary>
        public bool ShouldRefuse(out ClickRefusal refusal)
        {
            double since = Now - _lastRunSeconds;

            if (since >= _windowSeconds)
            {
                refusal = default(ClickRefusal);
                return false;
            }

            // Rounded UP and floored at 1, so the message can never read "try again in 0 seconds".
            int wait = (int)Math.Ceiling(_windowSeconds - since);
            if (wait < 1) wait = 1;

            refusal = new ClickRefusal(
                wait,
                CommandDialogCopy.Throttled(_pastTensePhrase, wait),
                $"{_logLabel} debounced — {wait}s remaining.");
            return true;
        }

        /// <summary>
        /// Opens the window. Call it where the run actually PROCEEDS — see the note at the top of this
        /// file for why that placement belongs to the caller and not to this type.
        /// </summary>
        public void Stamp() => _lastRunSeconds = Now;

        /// <summary>Closes the window so the next click is admitted. For a deliberate reset.</summary>
        public void Reset() => _lastRunSeconds = double.NegativeInfinity;
    }
}
