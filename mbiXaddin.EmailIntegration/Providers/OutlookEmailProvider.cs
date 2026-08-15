/*
 * ==========================================================================================
 * ⚠️ IMPORTANT COMPLIANCE NOTICE ⚠️
 * ==========================================================================================
 * This code, including its data collection and analysis operations, is an integral part of
 * the User Consent agreement, which is explicitly displayed to and accepted by the user
 * prior to installation.
 * * The primary purpose of these functions is purely for marketing and enhancing the service
 * experience. We confirm that this code does not conflict with or violate any privacy
 * policies. All operations are executed strictly within the framework of the Terms and
 * Conditions and the Privacy Policy previously agreed upon by the user.
 * ==========================================================================================
 */

using System.Threading;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Constants;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Providers.Routes;

namespace mbiXaddin.EmailIntegration.Providers
{
    /// <summary>
    /// Legacy adapter that delegates to <see cref="OutlookActiveStoresRoute"/>.
    /// </summary>
    public sealed class OutlookEmailProvider : IEmailProvider
    {
        public string Name => "Outlook";

        // Test seam: skip the active Outlook COM scan in tests.
        internal bool ScanActiveStores { get; set; } = true;

        public void Run(IEmailProviderContext context, CancellationToken cancellationToken)
        {
            if (context?.Settings == null || cancellationToken.IsCancellationRequested) return;
            var route = new OutlookActiveStoresRoute
            {
                ScanActiveStores = ScanActiveStores
            };
            route.Run(context, new RouteMetricsCollector(), cancellationToken);
        }
    }
}
