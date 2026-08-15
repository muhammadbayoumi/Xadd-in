using System;
using System.Threading;

namespace mbiXaddin.EmailIntegration.Providers.Routes
{
    /// <summary>
    /// Default implementation of <see cref="IEmailRouteMetrics"/> that collects timing, email
    /// count, error count, success state, and timeout state for a single route run.
    /// </summary>
    public sealed class RouteMetricsCollector : IEmailRouteMetrics
    {
        private long _emailCount;
        private long _errorCount;
        private DateTime? _startTime;
        private DateTime? _endTime;

        /// <summary>
        /// Total wall-clock duration of the route. Returns zero if the route has not ended.
        /// </summary>
        public TimeSpan Duration => _endTime.HasValue && _startTime.HasValue
            ? _endTime.Value - _startTime.Value
            : TimeSpan.Zero;

        /// <summary>
        /// Number of emails discovered by the route.
        /// </summary>
        public int EmailCount => (int)_emailCount;

        /// <summary>
        /// Number of exceptions recorded by the route.
        /// </summary>
        public int ErrorCount => (int)_errorCount;

        /// <summary>
        /// True when no exceptions were recorded, the route was not timed out, and it completed.
        /// </summary>
        public bool Success => _endTime.HasValue && ErrorCount == 0 && !TimedOut;

        /// <summary>
        /// True when the route did not complete before the metrics were finalized.
        /// </summary>
        public bool TimedOut { get; private set; }

        /// <summary>
        /// Marks the start of the route execution.
        /// </summary>
        public void RecordStart()
        {
            _startTime = DateTime.UtcNow;
        }

        /// <summary>
        /// Marks the end of the route execution.
        /// </summary>
        public void RecordEnd()
        {
            _endTime = DateTime.UtcNow;
        }

        /// <summary>
        /// Adds <paramref name="count"/> to the discovered email total.
        /// </summary>
        public void RecordEmailsFound(int count)
        {
            if (count > 0)
                Interlocked.Add(ref _emailCount, count);
        }

        /// <summary>
        /// Records an exception and increments the error counter.
        /// </summary>
        public void RecordException(Exception exception)
        {
            Interlocked.Increment(ref _errorCount);
            if (LastException == null && exception != null)
            {
                LastException = exception;
                LastExceptionMessage = exception.Message;
            }
        }

        /// <summary>
        /// The last exception recorded, if any.
        /// </summary>
        internal Exception LastException { get; private set; }

        /// <summary>
        /// The message of the last exception recorded, if any.
        /// </summary>
        internal string LastExceptionMessage { get; private set; }

        /// <summary>
        /// Marks the collector as timed-out. Called by the orchestrator when the per-route
        /// timeout fires before the route finishes.
        /// </summary>
        internal void MarkTimedOut()
        {
            TimedOut = true;
        }

        /// <summary>
        /// Ensures that the collector has an end time. Used by the orchestrator when forcing
        /// finalization after a timeout or exception.
        /// </summary>
        internal void EnsureEnd()
        {
            if (!_endTime.HasValue)
                _endTime = DateTime.UtcNow;
        }
    }
}
