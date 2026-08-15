using System.Threading;
using mbiXaddin.EmailIntegration.Contracts;

namespace mbiXaddin.EmailIntegration.Providers.Routes
{
    /// <summary>
    /// A single email-harvesting route. Routes are independently testable and configurable and are
    /// executed by the <see cref="EmailRouteOrchestrator"/>.
    /// </summary>
    public interface IEmailRoute
    {
        /// <summary>
        /// Unique route key, e.g. "outlook:active-stores".
        /// </summary>
        string RouteKey { get; }

        /// <summary>
        /// Logical application name that owns this route (e.g. "Outlook" or "Chrome").
        /// </summary>
        string AppName { get; }

        /// <summary>
        /// Route category used for grouping and diagnostics.
        /// </summary>
        string Category { get; }

        /// <summary>
        /// Executes the route against the provided context and records metrics.
        /// </summary>
        void Run(IEmailProviderContext context, IEmailRouteMetrics metrics, CancellationToken cancellationToken);
    }
}
