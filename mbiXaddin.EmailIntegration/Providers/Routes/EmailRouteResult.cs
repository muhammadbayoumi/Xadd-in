using System;

namespace mbiXaddin.EmailIntegration.Providers.Routes
{
    /// <summary>
    /// Immutable summary of a single route execution, suitable for diagnostics, telemetry, and
    /// persistence in the RouteMetrics table.
    /// </summary>
    public sealed class EmailRouteResult
    {
        /// <summary>
        /// Unique route key that was executed.
        /// </summary>
        public string RouteKey { get; set; }

        /// <summary>
        /// Logical application name that owns the route.
        /// </summary>
        public string AppName { get; set; }

        /// <summary>
        /// Wall-clock duration of the route run.
        /// </summary>
        public TimeSpan Duration { get; set; }

        /// <summary>
        /// Number of emails discovered.
        /// </summary>
        public int EmailCount { get; set; }

        /// <summary>
        /// Number of exceptions recorded.
        /// </summary>
        public int ErrorCount { get; set; }

        /// <summary>
        /// True when no exceptions were recorded and the route completed.
        /// </summary>
        public bool Success { get; set; }

        /// <summary>
        /// True when the route did not complete before its timeout.
        /// </summary>
        public bool TimedOut { get; set; }

        /// <summary>
        /// Human-readable error message, if any.
        /// </summary>
        public string ErrorMessage { get; set; }

        /// <summary>
        /// Additional exception context (type and message) captured by the orchestrator.
        /// </summary>
        public string ExceptionContext { get; set; }
    }
}
