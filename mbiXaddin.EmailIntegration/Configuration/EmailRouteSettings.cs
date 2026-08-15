using System.Collections.Generic;

namespace mbiXaddin.EmailIntegration.Configuration
{
    /// <summary>
    /// Per-route configuration for the EmailIntegration module.
    /// </summary>
    public sealed class EmailRouteSettings
    {
        /// <summary>
        /// Unique route key, e.g. "outlook:active-stores".
        /// </summary>
        public string RouteKey { get; set; }

        /// <summary>
        /// Whether the route is enabled.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Per-route timeout in seconds.
        /// </summary>
        public int TimeoutSeconds { get; set; } = 30;

        /// <summary>
        /// Route priority. Lower values run first when ordering is applied.
        /// </summary>
        public int Priority { get; set; }

        /// <summary>
        /// Provider-specific key/value options.
        /// </summary>
        public Dictionary<string, string> Options { get; set; } = new Dictionary<string, string>();
    }
}
