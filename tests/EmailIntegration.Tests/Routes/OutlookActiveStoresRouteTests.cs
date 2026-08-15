using System;
using System.Threading;
using mbiXaddin.EmailIntegration.Providers.Routes;
using Xunit;

namespace EmailIntegration.Tests.Routes
{
    public class OutlookActiveStoresRouteTests : ProviderTestBase
    {
        [SkippableFact]
        public void Run_ActiveStores_SkippedWhenOutlookUnavailable()
        {
            Skip.If(Type.GetTypeFromProgID("Outlook.Application") != null,
                "Outlook is installed; skipping because it would launch the real application.");

            var route = new OutlookActiveStoresRoute();
            var exception = Record.Exception(() => route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None));
            Assert.Null(exception);
        }

        [Fact]
        public void Run_WhenScanDisabled_DoesNothing()
        {
            var route = new OutlookActiveStoresRoute
            {
                ScanActiveStores = false
            };
            route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);
            Assert.Empty(Storage.SavedEmails);
        }
    }
}
