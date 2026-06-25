// LogMode.cs — runtime logging mode (Developer vs User) via a build-time switch.
// Decides the local-file minimum severity; error capture and telemetry stay on in both modes.

using mbiXaddin.Core.Diagnostics;

namespace mbiXaddin.Infrastructure.Logging
{
    /// <summary>
    /// Runtime logging mode (logging roadmap B.1).
    ///   • <see cref="Developer"/> — full verbose LOCAL file (Debug and above), for building and
    ///     diagnosing the tool on a test machine.
    ///   • <see cref="User"/>      — the local file records errors only; the telemetry channel STILL
    ///     forwards errors (with breadcrumbs) to the developer, so problems are reported from every
    ///     machine regardless of mode.
    /// </summary>
    public enum RuntimeMode
    {
        User = 0,
        Developer = 1
    }

    /// <summary>
    /// Decides the <see cref="RuntimeMode"/> via a simple build-time switch, which is how the project
    /// ships two outputs: a normal "people" build (verbose logging OFF) and a "diagnostic" build for
    /// testers (verbose logging ON).
    ///
    /// IMPORTANT: error capture + telemetry stay ON in BOTH builds — the switch ONLY controls the
    /// verbose LOCAL file log. So you always receive errors from every user; the diagnostic build
    /// just additionally keeps a full local file on the test machines.
    /// </summary>
    public static class LogMode
    {
        // ═══════════════════════════════════════════════════════════════════════════════════════
        //  THE SWITCH
        //  Flip to TRUE only for a diagnostic build handed to test machines, then build & ship THAT
        //  dll to the testers. Leave it FALSE for the public build everyone receives.
        //  (A DEBUG build is always Developer regardless of this flag — for your own dev machine.)
        // ═══════════════════════════════════════════════════════════════════════════════════════
        public const bool EnableDiagnosticLogging = false;

        /// <summary>The effective mode for this build/run.</summary>
        public static RuntimeMode Current => Resolve(EnableDiagnosticLogging, IsDebugBuild);

        /// <summary>
        /// Pure decision (no I/O, no build symbols) so it is fully unit-testable: Developer when the
        /// diagnostic switch is on OR this is a DEBUG build; otherwise User. Callers supply the inputs.
        /// </summary>
        public static RuntimeMode Resolve(bool diagnosticSwitch, bool isDebugBuild)
            => diagnosticSwitch || isDebugBuild ? RuntimeMode.Developer : RuntimeMode.User;

        /// <summary>
        /// Minimum severity WRITTEN TO THE LOCAL FILE for a mode (roadmap B.3):
        ///   • Developer → <see cref="Severity.Debug"/> (verbose — everything Debug and above).
        ///   • User      → <see cref="Severity.Error"/> (the "people" build records errors only).
        /// Pure and unit-testable. NOTE: breadcrumbs and the telemetry funnel keep richer context
        /// (Debug+) in BOTH modes — that lower gate lives in LoggerService, not here.
        /// </summary>
        public static Severity FileMinSeverity(RuntimeMode mode)
            => mode == RuntimeMode.Developer ? Severity.Debug : Severity.Error;

        private static bool IsDebugBuild
        {
            get
            {
#if DEBUG
                return true;
#else
                return false;
#endif
            }
        }
    }
}
