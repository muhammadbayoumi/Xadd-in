using System;

namespace mbiXaddin.EmailIntegration.Providers.Routes
{
    /// <summary>
    /// Metrics sink used by a route to report progress and outcomes.
    /// </summary>
    public interface IEmailRouteMetrics
    {
        /// <summary>
        /// Marks the start of the route execution.
        /// </summary>
        void RecordStart();

        /// <summary>
        /// Marks the end of the route execution.
        /// </summary>
        void RecordEnd();

        /// <summary>
        /// Records the number of emails discovered by the route.
        /// </summary>
        void RecordEmailsFound(int count);

        /// <summary>
        /// Records an exception encountered during route execution.
        /// </summary>
        void RecordException(Exception exception);
    }
}
